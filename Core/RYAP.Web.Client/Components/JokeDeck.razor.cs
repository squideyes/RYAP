using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using RYAP.Core;

namespace RYAP.Web.Client.Components;

/// <summary>
/// The jokes as a deck of cards: one at a time, flip for the punchline, rate it, deal the
/// next. Swipe, the arrow keys or the buttons move through it, wrapping at either end.
/// </summary>
public partial class JokeDeck
{
    private const double SwipeDistance = 50;

    private ElementReference front;
    private ElementReference back;
    private bool flipped;
    private bool moveFocus;
    private bool rating;
    private string? deal;
    private string? note;
    private int shownIndex = -1;
    private double touchX;
    private double touchY;

    [Inject]
    private IJokeService JokeService { get; set; } = default!;

    /// <summary>The deck, in the order it's dealt. Ratings update it in place.</summary>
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

    protected override void OnParametersSet()
    {
        // A new card is always dealt face down.
        if (Index != shownIndex)
        {
            flipped = false;
            note = null;
            shownIndex = Index;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!moveFocus)
            return;

        moveFocus = false;
        await (flipped ? back : front).FocusAsync();
    }

    private void Flip()
    {
        flipped = !flipped;
        moveFocus = true;
    }

    private Task NextAsync() => MoveAsync(1, "deal-next");

    private Task PreviousAsync() => MoveAsync(-1, "deal-prev");

    private Task MoveAsync(int step, string animation)
    {
        if (Jokes.Count == 0)
            return Task.CompletedTask;

        deal = animation;

        return IndexChanged.InvokeAsync((Index + step + Jokes.Count) % Jokes.Count);
    }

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
                note = "That rating got lost at sea. Try again?";
                return;
            }

            MyRatings[joke.Id] = stars;

            var position = Jokes.FindIndex(j => j.Id == joke.Id);

            if (position >= 0)
                Jokes[position] = joke with { Rating = summary };

            note = stars == 0 ? "Walk the plank, ye joke!" : "Thank ye for rating!";
        }
        finally
        {
            rating = false;
        }
    }
}
