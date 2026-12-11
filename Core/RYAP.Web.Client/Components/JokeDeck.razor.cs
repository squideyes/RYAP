using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using RYAP.Core;

namespace RYAP.Web.Client.Components;

/// <summary>
/// The jokes on the ship's sail, one at a time. Tapping the sail rolls it up onto the
/// lower spar and lets it down again with the punchline. The cannons (or a swipe, or the
/// arrow keys) bring in the next joke, wrapping at either end.
/// </summary>
public partial class JokeDeck
{
    private const double SwipeDistance = 50;
    private const int LongText = 70;
    private static readonly TimeSpan FurlTime = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan UnfurlTime = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan NoteTime = TimeSpan.FromSeconds(3);

    // Jokes already reported as seen this visit, and the reports in flight, chained so one goes
    // at a time: each reply rewrites the whole cookie, so two at once could lose one.
    private readonly HashSet<int> reported = [];
    private Task reporting = Task.CompletedTask;

    private ElementReference front;
    private ElementReference back;
    private bool flipped;
    private bool moveFocus;
    private bool rating;
    private Roll roll;
    private Side pressed;
    private int portShots;
    private int starboardShots;
    private string? note;
    private int shownIndex = -1;
    private double touchX;
    private double touchY;

    private enum Roll
    {
        None,
        Up,
        Down
    }

    private enum Side
    {
        None,
        Port,
        Starboard
    }

    [Inject]
    private IJokeService JokeService { get; set; } = default!;

    /// <summary>The jokes, in the order they're shown. Ratings update it in place.</summary>
    [Parameter, EditorRequired]
    public List<Joke> Jokes { get; set; } = [];

    /// <summary>This visitor's ratings by joke id. Ratings update it in place.</summary>
    [Parameter, EditorRequired]
    public Dictionary<int, int> MyRatings { get; set; } = [];

    [Parameter]
    public int Index { get; set; }

    [Parameter]
    public EventCallback<int> IndexChanged { get; set; }

    private Joke Current => Jokes[Math.Clamp(Index, 0, Jokes.Count - 1)];

    private int? MyStars => MyRatings.TryGetValue(Current.Id, out var stars) ? stars : null;

    private bool Busy => roll == Roll.Up;

    private string? RigClass => roll switch
    {
        Roll.Up => "furling",
        Roll.Down => "unfurling",
        _ => null
    };

    private static string? SizeClass(string text) => text.Length > LongText ? "long" : null;

    // "R–cana" is one word: keep a line from breaking at its dash (word joiners around it).
    private static string KeepTogether(string text) => text
        .Replace("R–", "R⁠–⁠", StringComparison.Ordinal)
        .Replace("R-", "R⁠-⁠", StringComparison.Ordinal);

    protected override void OnParametersSet()
    {
        // A new joke always arrives question side out, its sail dropping from the yard.
        if (Index == shownIndex)
            return;

        if (shownIndex >= 0)
            _ = SettleAsync();

        flipped = false;
        note = null;
        shownIndex = Index;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (moveFocus)
        {
            moveFocus = false;
            await (flipped ? back : front).FocusAsync();
        }

        // Only runs once the page is interactive, so a prerender doesn't count as seeing a joke.
        if (Jokes.Count > 0 && reported.Add(Current.Id))
            reporting = ReportSeenAsync(reporting, Current.Id);
    }

    private async Task ReportSeenAsync(Task earlier, int jokeId)
    {
        await earlier;
        await JokeService.MarkSeenAsync(jokeId, CancellationToken.None);
    }

    // Roll the sail up onto the boom, turn it over at the top, let it drop again. The
    // timings match the furl and unfurl animations in JokeDeck.razor.css.
    private async Task FlipAsync()
    {
        if (roll == Roll.Up)
            return;

        var joke = Index;

        roll = Roll.Up;
        await Task.Delay(FurlTime);

        if (joke != Index)
            return;

        flipped = !flipped;
        moveFocus = true;
        await SettleAsync();
    }

    private async Task SettleAsync()
    {
        var joke = Index;

        roll = Roll.Down;
        StateHasChanged();
        await Task.Delay(UnfurlTime);

        if (joke != Index || roll != Roll.Down)
            return;

        roll = Roll.None;
        StateHasChanged();
    }

    private void Press(Side side) => pressed = side;

    private void Release() => pressed = Side.None;

    private Task NextAsync()
    {
        starboardShots++;
        return MoveAsync(1);
    }

    private Task PreviousAsync()
    {
        portShots++;
        return MoveAsync(-1);
    }

    private Task MoveAsync(int step) => Jokes.Count == 0
        ? Task.CompletedTask
        : IndexChanged.InvokeAsync((Index + step + Jokes.Count) % Jokes.Count);

    private Task OnKeyDownAsync(KeyboardEventArgs e) => e.Key switch
    {
        "ArrowRight" => NextAsync(),
        "ArrowLeft" => PreviousAsync(),
        _ => Task.CompletedTask
    };

    private void OnTouchStart(TouchEventArgs e)
    {
        if (e.ChangedTouches is [var touch, ..])
            (touchX, touchY) = (touch.ClientX, touch.ClientY);
    }

    private Task OnTouchEndAsync(TouchEventArgs e)
    {
        if (e.ChangedTouches is not [var touch, ..])
            return Task.CompletedTask;

        var dx = touch.ClientX - touchX;
        var dy = touch.ClientY - touchY;

        if (Math.Abs(dx) < SwipeDistance || Math.Abs(dx) < Math.Abs(dy))
            return Task.CompletedTask;

        return dx < 0 ? NextAsync() : PreviousAsync();
    }

    private async Task RateAsync(int stars)
    {
        if (rating)
            return;

        var joke = Current;

        rating = true;
        note = null;

        try
        {
            var summary = await JokeService.RateAsync(joke.Id, stars, CancellationToken.None);

            if (summary is null)
            {
                note = "That rating got lost at sea. Try again, matey?";
                return;
            }

            MyRatings[joke.Id] = stars;

            var position = Jokes.FindIndex(j => j.Id == joke.Id);

            if (position >= 0)
                Jokes[position] = joke with { Rating = summary };

            note = stars == 0 ? "Walk the plank, ye joke!" : "Thank ye fer ratin'!";
        }
        finally
        {
            rating = false;
        }

        _ = FadeNoteAsync(note);
    }

    // After a moment the thanks gives way to the crew's average and the visitor's vote.
    private async Task FadeNoteAsync(string? shown)
    {
        await Task.Delay(NoteTime);

        if (note is null || !ReferenceEquals(note, shown))
            return;

        note = null;
        StateHasChanged();
    }
}
