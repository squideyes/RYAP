using System.Globalization;
using Dapper;
using RYAP.Core;

namespace RYAP.Data;

public sealed class SqliteJokeRepository(SqliteConnectionFactory connections) : IJokeRepository
{
    private const string DateFormat = "yyyy-MM-dd";

    // A joke from a teller who hasn't confirmed their address yet stays out of the crew's sight.
    private const string CrewCanSee = "(a.Email IS NULL OR a.EmailConfirmedOn IS NOT NULL)";

    private const string ModeratedSql = $"""
        SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName, a.Location AS AuthorLocation,
               a.Email AS AuthorEmail, j.AddedOn, j.Status,
               COALESCE(r.RatingCount, 0) AS RatingCount,
               COALESCE(r.RatingAverage, 0.0) AS RatingAverage
        FROM Jokes j
        JOIN Authors a ON a.Id = j.AuthorId
        LEFT JOIN (
            SELECT JokeId, COUNT(*) AS RatingCount, AVG(Stars) AS RatingAverage
            FROM Ratings
            GROUP BY JokeId
        ) r ON r.JokeId = j.Id
        WHERE {CrewCanSee}
        """;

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
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var row = await connection.QuerySingleOrDefaultAsync<ModeratedRow>(new CommandDefinition(
            ModeratedSql + " AND j.Id = @Id", new { Id = jokeId }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return row is null ? null : ToModerated(row);
    }

    public async Task<IReadOnlyList<ModeratedJoke>> GetForModerationAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<ModeratedRow>(new CommandDefinition(
            ModeratedSql + " ORDER BY j.Id DESC", cancellationToken: cancellationToken)).ConfigureAwait(false);

        return [.. rows.Select(ToModerated)];
    }

    public async Task<EditOutcome> UpdateAsync(JokeEdit edit, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var authorId = await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT AuthorId FROM Jokes WHERE Id = @Id",
            new { edit.Id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (authorId is null)
            return EditOutcome.NotFound;

        var questionTaken = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM Jokes WHERE Question = @Question AND Id <> @Id",
            new { Question = edit.Question.Trim(), edit.Id }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (questionTaken > 0)
            return EditOutcome.DuplicateQuestion;

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE Jokes SET Question = @Question, Answer = @Answer, UpdatedOn = @UpdatedOn WHERE Id = @Id;
            UPDATE Authors SET Name = @Name, Location = @Location WHERE Id = @AuthorId;
            """,
            new
            {
                edit.Id,
                Question = edit.Question.Trim(),
                Answer = edit.Answer.Trim(),
                UpdatedOn = ToText(nowUtc),
                Name = edit.AuthorName.Trim(),
                Location = edit.AuthorLocation.Trim(),
                AuthorId = authorId
            },
            transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return EditOutcome.Saved;
    }

    public async Task<JokeRating?> RateAsync(
        int jokeId, string voterId, string? networkId, int stars, DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(voterId);
        ArgumentOutOfRangeException.ThrowIfLessThan(stars, RatingRules.MinStars);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stars, RatingRules.MaxStars);

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // A voter new to this joke, on a network that already has its share of votes on it,
        // takes the place of that network's oldest vote.
        if (networkId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                DELETE FROM Ratings
                WHERE JokeId = @JokeId AND VoterId IN (
                    SELECT VoterId FROM Ratings
                    WHERE JokeId = @JokeId AND NetworkId = @NetworkId AND VoterId <> @VoterId
                    ORDER BY RatedOnUtc, VoterId
                    LIMIT MAX(0, (
                        SELECT COUNT(*) FROM Ratings
                        WHERE JokeId = @JokeId AND NetworkId = @NetworkId AND VoterId <> @VoterId
                    ) - @MaxVoters + 1))
                AND NOT EXISTS (SELECT 1 FROM Ratings WHERE JokeId = @JokeId AND VoterId = @VoterId)
                """,
                new { JokeId = jokeId, VoterId = voterId, NetworkId = networkId, MaxVoters = RatingRules.MaxVotersPerNetwork },
                transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        var saved = await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO Ratings (JokeId, VoterId, NetworkId, Stars, RatedOnUtc)
            SELECT @JokeId, @VoterId, @NetworkId, @Stars, @RatedOnUtc
            WHERE EXISTS (SELECT 1 FROM Jokes WHERE Id = @JokeId AND Status = @Approved)
            ON CONFLICT (JokeId, VoterId) DO UPDATE
                SET Stars = excluded.Stars, RatedOnUtc = excluded.RatedOnUtc,
                    NetworkId = COALESCE(excluded.NetworkId, NetworkId)
            """,
            new
            {
                JokeId = jokeId,
                VoterId = voterId,
                NetworkId = networkId,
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
        const string sql = $"""
            SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName,
                   a.Location AS AuthorLocation, a.Email AS AuthorEmail, j.UpdatedOn
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            WHERE j.Status = @Submitted AND {CrewCanSee}
            ORDER BY j.Id
            """;

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);

        var rows = await connection.QueryAsync<PendingRow>(new CommandDefinition(
            sql, new { Submitted = (int)JokeStatus.Submitted }, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return [.. rows.Select(ToPending)];
    }

    private static PendingJoke ToPending(PendingRow r) => new(
        (int)r.Id, r.Question, r.Answer, r.AuthorName, r.AuthorLocation, r.AuthorEmail,
        DateTime.Parse(r.UpdatedOn, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal));

    public async Task<SubmissionReceipt> SubmitAsync(
        Contribution contribution, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contribution);

        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var author = await connection.QuerySingleOrDefaultAsync<AuthorRow>(new CommandDefinition(
            "SELECT Id, Status, EmailConfirmedOn FROM Authors WHERE Email = @Email",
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

        return new SubmissionReceipt(
            SubmissionOutcome.Saved, (int)jokeId, (int)authorId, author?.EmailConfirmedOn is not null);
    }

    public async Task<EmailConfirmation?> ConfirmEmailAsync(
        int authorId, string email, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var author = await connection.QuerySingleOrDefaultAsync<AuthorRow>(new CommandDefinition(
            "SELECT Id, Name, Status, EmailConfirmedOn FROM Authors WHERE Id = @Id AND Email = @Email",
            new { Id = authorId, Email = email }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (author is null or { Status: (long)AuthorStatus.Blacklisted })
            return null;

        if (author.EmailConfirmedOn is not null)
            return new EmailConfirmation(author.Name, NewlyConfirmed: false, Held: []);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Authors SET EmailConfirmedOn = @Now WHERE Id = @Id",
            new { Id = authorId, Now = ToText(nowUtc) }, transaction, cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        var held = await connection.QueryAsync<PendingRow>(new CommandDefinition(
            """
            SELECT j.Id, j.Question, j.Answer, a.Name AS AuthorName,
                   a.Location AS AuthorLocation, a.Email AS AuthorEmail, j.UpdatedOn
            FROM Jokes j
            JOIN Authors a ON a.Id = j.AuthorId
            WHERE j.AuthorId = @Id AND j.Status = @Submitted
            ORDER BY j.Id
            """,
            new { Id = authorId, Submitted = (int)JokeStatus.Submitted }, transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new EmailConfirmation(author.Name, NewlyConfirmed: true, [.. held.Select(ToPending)]);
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

    private static ModeratedJoke ToModerated(ModeratedRow row) => new(
        (int)row.Id, row.Question, row.Answer, row.AuthorName, row.AuthorLocation, row.AuthorEmail,
        DateOnly.ParseExact(row.AddedOn, DateFormat, CultureInfo.InvariantCulture), (JokeStatus)row.Status,
        new JokeRating((int)row.RatingCount, row.RatingAverage));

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
        public string? AuthorEmail { get; init; }
        public string AddedOn { get; init; } = "";
        public long Status { get; init; }
        public long RatingCount { get; init; }
        public double RatingAverage { get; init; }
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
        public string Name { get; init; } = "";
        public long Status { get; init; }
        public string? EmailConfirmedOn { get; init; }
    }
}
