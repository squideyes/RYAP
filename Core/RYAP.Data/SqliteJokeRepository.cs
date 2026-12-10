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
                   a.Location AS AuthorLocation, j.AddedOn,
                   COALESCE(r.RatingCount, 0) AS RatingCount,
                   COALESCE(r.RatingAverage, 0.0) AS RatingAverage
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            LEFT JOIN (
                SELECT JokeId, COUNT(*) AS RatingCount, AVG(Stars) AS RatingAverage
                FROM Ratings
                GROUP BY JokeId
            ) r ON r.JokeId = j.Id
            WHERE j.Status = @Approved
            ORDER BY j.Id
            """;

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<JokeRow>(new CommandDefinition(
            sql, new { Approved = (int)JokeStatus.Approved }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return [.. rows.Select(r => new Joke(
            (int)r.Id, r.Question, r.Answer, r.AuthorName, r.AuthorLocation,
            DateOnly.ParseExact(r.AddedOn, DateFormat, CultureInfo.InvariantCulture),
            new JokeRating((int)r.RatingCount, r.RatingAverage)))];
    }

    public async Task<ModeratedJoke?> FindAsync(int jokeId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName,
                   a.Location AS AuthorLocation, j.Status
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            WHERE j.Id = @Id
            """;

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var row = await connection.QuerySingleOrDefaultAsync<ModeratedRow>(new CommandDefinition(
            sql, new { Id = jokeId }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return row is null
            ? null
            : new ModeratedJoke(
                (int)row.Id, row.Question, row.Answer, row.AuthorName, row.AuthorLocation,
                (JokeStatus)row.Status);
    }

    public async Task<JokeRating?> RateAsync(
        int jokeId, string voterId, int stars, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(voterId);
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, RatingRules.MinStars);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars, RatingRules.MaxStars);

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var saved = await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO Ratings (JokeId, VoterId, Stars, RatedOnUtc)
            SELECT @JokeId, @VoterId, @Stars, @RatedOnUtc
            WHERE EXISTS (SELECT 1 FROM Jokes WHERE Id = @JokeId AND Status = @Approved)
            ON CONFLICT (JokeId, VoterId) DO UPDATE
                SET Stars = excluded.Stars, RatedOnUtc = excluded.RatedOnUtc
            """,
            new
            {
                JokeId = jokeId,
                VoterId = voterId,
                Stars = stars,
                RatedOnUtc = ToText(nowUtc),
                Approved = (int)JokeStatus.Approved
            },
            transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (saved == 0)
            return null;

        var summary = await connection.QuerySingleAsync<RatingRow>(new CommandDefinition(
            "SELECT COUNT(*) AS RatingCount, AVG(Stars) AS RatingAverage FROM Ratings WHERE JokeId = @JokeId",
            new { JokeId = jokeId }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new JokeRating((int)summary.RatingCount, summary.RatingAverage);
    }

    public async Task<IReadOnlyDictionary<int, int>> GetRatingsByVoterAsync(
        string voterId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<VoterRatingRow>(new CommandDefinition(
            "SELECT JokeId, Stars FROM Ratings WHERE VoterId = @VoterId",
            new { VoterId = voterId }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return rows.ToDictionary(r => (int)r.JokeId, r => (int)r.Stars);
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

    public async Task<SubmissionReceipt> SubmitAsync(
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
            return new SubmissionReceipt(SubmissionOutcome.AuthorBlocked);

        var questionTaken = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM Jokes WHERE Question = @Question",
            new { Question = contribution.Question.Trim() }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (questionTaken > 0)
            return new SubmissionReceipt(SubmissionOutcome.DuplicateQuestion);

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

        var jokeId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO Jokes (AuthorId, Question, Answer, AddedOn, UpdatedOn, Status)
            VALUES (@AuthorId, @Question, @Answer, @AddedOn, @UpdatedOn, @Submitted)
            RETURNING Id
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

        return new SubmissionReceipt(SubmissionOutcome.Saved, (int)jokeId);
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
        public long RatingCount { get; init; }
        public double RatingAverage { get; init; }
    }

    private sealed class ModeratedRow
    {
        public long Id { get; init; }
        public string Question { get; init; } = "";
        public string Answer { get; init; } = "";
        public string AuthorName { get; init; } = "";
        public string AuthorLocation { get; init; } = "";
        public long Status { get; init; }
    }

    private sealed class RatingRow
    {
        public long RatingCount { get; init; }
        public double RatingAverage { get; init; }
    }

    private sealed class VoterRatingRow
    {
        public long JokeId { get; init; }
        public long Stars { get; init; }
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
