using System.IO.Compression;
using Microsoft.Data.Sqlite;
using RYAP.Data;
using RYAP.Data.Backups;

namespace RYAP.UnitTests.Data;

public sealed class BackupArchiveTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WriteAsync_ZipsADatabaseThatOpensWithEveryJoke()
    {
        await using var database = await TestDatabase.CreateAsync(Token);
        using var zip = new MemoryStream();

        await BackupArchive.WriteAsync(database.Connections, Path.Combine(database.Directory, "none"), zip, Token);

        var restored = Path.Combine(database.Directory, "restored.db");
        await using (var archive = new ZipArchive(new MemoryStream(zip.ToArray()), ZipArchiveMode.Read))
        {
            archive.Entries.Select(e => e.FullName).ShouldBe([BackupArchive.DatabaseEntry]);
            await archive.Entries[0].ExtractToFileAsync(restored, Token);
        }

        var jokes = await new SqliteJokeRepository(new SqliteConnectionFactory($"Data Source={restored}")).GetApprovedAsync(Token);
        jokes.Count.ShouldBe(Contributions.SeededJokeCount);
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public async Task WriteAsync_TakesTheCrewsEmailWording()
    {
        await using var database = await TestDatabase.CreateAsync(Token);
        var templates = Path.Combine(database.Directory, "email-templates");
        Directory.CreateDirectory(templates);
        await File.WriteAllTextAsync(Path.Combine(templates, "newjoke.txt"), "Ahoy, crew!", Token);
        using var zip = new MemoryStream();

        await BackupArchive.WriteAsync(database.Connections, templates, zip, Token);

        await using var archive = new ZipArchive(new MemoryStream(zip.ToArray()), ZipArchiveMode.Read);
        var wording = archive.GetEntry(BackupArchive.TemplatesFolder + "newjoke.txt").ShouldNotBeNull();
        using var reader = new StreamReader(await wording.OpenAsync(Token));
        (await reader.ReadToEndAsync(Token)).ShouldBe("Ahoy, crew!");
    }
}
