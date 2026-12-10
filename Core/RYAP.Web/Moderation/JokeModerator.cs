using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.Web.Moderation;

/// <summary>
/// What the crew can do to a joke: change its words, put it on the site or turn it away.
/// The teller hears about a decision by email if they left an address and the crew says so.
/// </summary>
internal sealed class JokeModerator(IJokeRepository jokes, JokeEmails emails, TimeProvider clock)
{
    public Task<EditOutcome> SaveAsync(JokeEdit edit, CancellationToken cancellationToken) =>
        jokes.UpdateAsync(edit, Now, cancellationToken);

    /// <summary>Sets the joke's status. Returns the joke as it now stands, or null if it's gone.</summary>
    public async Task<ModeratedJoke?> DecideAsync(
        int jokeId, JokeStatus status, bool tellAuthor, CancellationToken cancellationToken)
    {
        if (!await jokes.SetStatusAsync(jokeId, status, Now, cancellationToken))
            return null;

        var joke = await jokes.FindAsync(jokeId, cancellationToken);

        if (joke is not null && tellAuthor)
            emails.Decided(joke, status);

        return joke;
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
}
