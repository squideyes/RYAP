using RYAP.Data;

namespace RYAP.UnitTests.Data;

public sealed class DatabaseMigratorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MigrateAsync_IsSafeToRunAgain()
    {
        await using var database = await TestDatabase.CreateAsync(Token);

        await database.CreateMigrator(TestClock.Default).MigrateAsync(Token);

        var jokes = await new SqliteJokeRepository(database.Connections).GetApprovedAsync(Token);
        jokes.Count.ShouldBe(Contributions.SeededJokeCount);
        Directory.GetFiles(database.Directory, "*.bak-*").ShouldBeEmpty();
    }

    [Fact]
    public async Task MigrateAsync_BacksUpAnExistingDatabaseBeforeApplyingScripts()
    {
        await using var database = await TestDatabase.CreateAsync(Token);
        await ForgetLastScriptAsync(database);

        await database.CreateMigrator(TestClock.Default).MigrateAsync(Token);

        var backup = Directory.GetFiles(database.Directory, "*.bak-*").ShouldHaveSingleItem();
        Path.GetFileName(backup).ShouldBe("ryap.db.bak-20261209T153000Z");
    }

    // Makes DbUp think the seed script is new; re-running it then fails on the
    // existing rows, which is fine here: only the backup taken first matters.
    private static async Task ForgetLastScriptAsync(TestDatabase database)
    {
        await using var connection = await database.Connections.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SchemaVersions WHERE ScriptName LIKE '%0002_SeedJokes.sql'";
        (await command.ExecuteNonQueryAsync(Token)).ShouldBe(1);

        await using var wipe = connection.CreateCommand();
        wipe.CommandText = "DELETE FROM Jokes; DELETE FROM Authors;";
        await wipe.ExecuteNonQueryAsync(Token);
    }
}
