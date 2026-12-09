using System.Globalization;
using Dapper;
using RYAP.Core;

namespace RYAP.Data;

public sealed class SqliteJokeRepository(SqliteConnectionFactory connections) : IJokeRepository
{
    private const string DateFormat = "yyyy-MM-dd";

    public async Task<IReadOnlyList<Joke>> GetApprovedAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName,
                   a.Location AS AuthorLocation, j.AddedOn
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            WHERE j.Status = @Approved
            ORDER BY j.Id
            """;

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<JokeRow>(new CommandDefinition(
            sql, new { Approved = (int)JokeStatus.Approved }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return [.. rows.Select(r => new Joke(
            (int)r.Id, r.Question, r.Answer, r.AuthorName, r.AuthorLocation,
            DateOnly.ParseExact(r.AddedOn, DateFormat, CultureInfo.InvariantCulture)))];
    }

    public async Task<IReadOnlyList<PendingJoke>> GetSubmittedAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName,
                   a.Location AS AuthorLocation, a.Email AS AuthorEmail, j.UpdatedOn
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            WHERE j.Status = @Submitted
            ORDER BY j.Id
            """;

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<PendingRow>(new CommandDefinition(
            sql, new { Submitted = (int)JokeStatus.Submitted }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return [.. rows.Select(r => new PendingJoke(
            (int)r.Id, r.Question, r.Answer, r.AuthorName, r.AuthorLocation, r.AuthorEmail,
            DateTime.Parse(r.UpdatedOn, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal)))];
    }

    public async Task<SubmissionOutcome> SubmitAsync(
        Contribution contribution, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contribution);

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var author = await connection.QuerySingleOrDefaultAsync<AuthorRow>(new CommandDefinition(
            "SELECT Id, Status FROM Authors WHERE Email = @Email",
            new { Email = contribution.Email.Trim() }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (author is { Status: (long)AuthorStatus.Blacklisted })
            return SubmissionOutcome.AuthorBlocked;

        var questionTaken = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM Jokes WHERE Question = @Question",
            new { Question = contribution.Question.Trim() }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (questionTaken > 0)
            return SubmissionOutcome.DuplicateQuestion;

        var authorId = author?.Id ?? await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO Authors (Name, Location, Email, Status)
            VALUES (@Name, @Location, @Email, @CanPost)
            RETURNING Id
            """,
            new
            {
                Name = contribution.Name.Trim(),
                Location = contribution.Location.Trim(),
                Email = contribution.Email.Trim(),
                CanPost = (int)AuthorStatus.CanPost
            },
            transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO Jokes (AuthorId, Question, Answer, AddedOn, UpdatedOn, Status)
            VALUES (@AuthorId, @Question, @Answer, @AddedOn, @UpdatedOn, @Submitted)
            """,
            new
            {
                AuthorId = authorId,
                Question = contribution.Question.Trim(),
                Answer = contribution.Answer.Trim(),
                AddedOn = nowUtc.ToString(DateFormat, CultureInfo.InvariantCulture),
                UpdatedOn = ToText(nowUtc),
                Submitted = (int)JokeStatus.Submitted
            },
            transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return SubmissionOutcome.Saved;
    }

    public async Task<bool> SetStatusAsync(
        int jokeId, JokeStatus status, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var changed = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Jokes SET Status = @Status, UpdatedOn = @UpdatedOn WHERE Id = @Id",
            new { Id = jokeId, Status = (int)status, UpdatedOn = ToText(nowUtc) },
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        return changed == 1;
    }

    private static string ToText(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    // SQLite hands back INTEGER as Int64 and dates as TEXT, so rows are read raw and mapped here.
    private sealed class JokeRow
    {
        public long Id { get; init; }
        public string Question { get; init; } = "";
        public string Answer { get; init; } = "";
        public string AuthorName { get; init; } = "";
        public string AuthorLocation { get; init; } = "";
        public string AddedOn { get; init; } = "";
    }

    private sealed class PendingRow
    {
        public long Id { get; init; }
        public string Question { get; init; } = "";
        public string Answer { get; init; } = "";
        public string AuthorName { get; init; } = "";
        public string AuthorLocation { get; init; } = "";
        public string? AuthorEmail { get; init; }
        public string UpdatedOn { get; init; } = "";
    }

    private sealed class AuthorRow
    {
        public long Id { get; init; }
        public long Status { get; init; }
    }
}
