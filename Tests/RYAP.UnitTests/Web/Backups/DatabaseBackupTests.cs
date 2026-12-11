using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RYAP.Core.Backups;
using RYAP.Web.Backups;

namespace RYAP.UnitTests.Web.Backups;

public sealed class DatabaseBackupTests
{
    private readonly FakeStore store = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunAsync_UploadsTodaysBackup()
    {
        await using var database = await TestDatabase.CreateAsync(Token);

        var name = await Backup(database).RunAsync(Token);

        name.ShouldBe(BackupNames.For(TestClock.DefaultNow));
        store.Files[name].Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task RunAsync_DeletesBackupsPastTheirKeep()
    {
        await using var database = await TestDatabase.CreateAsync(Token);
        var old = BackupNames.For(TestClock.DefaultNow.AddDays(-31));
        var recent = BackupNames.For(TestClock.DefaultNow.AddDays(-29));
        store.Files[old] = [1];
        store.Files[recent] = [1];

        await Backup(database).RunAsync(Token);

        store.Files.Keys.ShouldBe([recent, BackupNames.For(TestClock.DefaultNow)], ignoreOrder: true);
    }

    [Theory]
    [InlineData("2026-12-09T06:00:00Z", 1)]
    [InlineData("2026-12-09T07:00:00Z", 24)]
    [InlineData("2026-12-09T15:30:00Z", 15.5)]
    public void UntilNext_IsTheTimeToTheNextRun(string now, double hours)
    {
        BackupService.UntilNext(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture), new TimeOnly(7, 0))
            .ShouldBe(TimeSpan.FromHours(hours));
    }

    private DatabaseBackup Backup(TestDatabase database) =>
        new(database.Connections, store, Options.Create(new BackupOptions()), TestClock.Default,
            NullLogger<DatabaseBackup>.Instance);

    private sealed class FakeStore : IBackupStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public async Task UploadAsync(string name, Stream content, CancellationToken cancellationToken)
        {
            using var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);
            Files[name] = copy.ToArray();
        }

        public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>([.. Files.Keys]);

        public Task DeleteAsync(string name, CancellationToken cancellationToken)
        {
            Files.Remove(name);
            return Task.CompletedTask;
        }
    }
}
