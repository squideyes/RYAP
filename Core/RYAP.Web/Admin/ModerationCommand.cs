using System.Globalization;
using RYAP.Core;

namespace RYAP.Web.Admin;

/// <summary>
/// Approve or reject contributed jokes from the command line, e.g. on the droplet:
/// <c>docker exec ryap dotnet RYAP.Web.dll jokes list</c>.
/// </summary>
internal static class ModerationCommand
{
    private const string Verb = "jokes";

    public static bool Matches(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Verb, StringComparison.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(
        string[] args, IJokeRepository repository, TimeProvider clock, TextWriter output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(output);

        var sub = args.Length > 1 ? args[1].ToLowerInvariant() : "";

        switch (sub)
        {
            case "list":
                return await ListAsync(repository, output, cancellationToken);

            case "approve" or "reject" when args.Length == 3
                && int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var id):
                var status = sub == "approve" ? JokeStatus.Approved : JokeStatus.Rejected;

                if (await repository.SetStatusAsync(id, status, clock.GetUtcNow().UtcDateTime, cancellationToken))
                {
                    await output.WriteLineAsync($"Joke {id} is now {status}.".AsMemory(), cancellationToken);
                    return 0;
                }

                await output.WriteLineAsync($"No joke has id {id}.".AsMemory(), cancellationToken);
                return 1;

            default:
                await output.WriteLineAsync("Usage: RYAP.Web jokes list | approve <id> | reject <id>".AsMemory(), cancellationToken);
                return 2;
        }
    }

    private static async Task<int> ListAsync(
        IJokeRepository repository, TextWriter output, CancellationToken cancellationToken)
    {
        var pending = await repository.GetSubmittedAsync(cancellationToken);

        if (pending.Count == 0)
        {
            await output.WriteLineAsync("No jokes are waiting for approval.".AsMemory(), cancellationToken);
            return 0;
        }

        foreach (var joke in pending)
        {
            await output.WriteLineAsync(string.Create(CultureInfo.InvariantCulture,
                $"#{joke.Id}  {joke.SubmittedOnUtc:yyyy-MM-dd HH:mm}Z  {joke.AuthorName} ({joke.AuthorLocation}) <{joke.AuthorEmail}>").AsMemory(),
                cancellationToken);
            await output.WriteLineAsync($"    Q: {joke.Question}".AsMemory(), cancellationToken);
            await output.WriteLineAsync($"    A: {joke.Answer}".AsMemory(), cancellationToken);
        }

        return 0;
    }
}
