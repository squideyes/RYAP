using RYAP.Core.Backups;

namespace RYAP.UnitTests.Core.Backups;

public sealed class BackupNamesTests
{
    private static readonly TimeSpan Month = TimeSpan.FromDays(30);

    [Fact]
    public void For_NamesABackupByWhenItWasTaken()
    {
        BackupNames.For(TestClock.DefaultNow).ShouldBe("ryap-20261209T153000Z.zip");
    }

    [Fact]
    public void TryParse_ReadsTheTimeBack()
    {
        BackupNames.TryParse(BackupNames.For(TestClock.DefaultNow), out var takenAt).ShouldBeTrue();

        takenAt.ShouldBe(TestClock.DefaultNow);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("ryap-yesterday.zip")]
    [InlineData("ryap-20261209T153000Z.tar")]
    public void TryParse_RefusesOtherFiles(string name)
    {
        BackupNames.TryParse(name, out _).ShouldBeFalse();
    }

    [Fact]
    public void Expired_AreTheBackupsOlderThanTheKeep()
    {
        var now = TestClock.DefaultNow;
        string[] names = [Taken(now, 0), Taken(now, 29), Taken(now, 31), Taken(now, 90), "notes.txt"];

        BackupNames.Expired(names, now, Month).ShouldBe([Taken(now, 31), Taken(now, 90)]);
    }

    [Fact]
    public void Expired_NeverIncludesTheNewestBackup()
    {
        var now = TestClock.DefaultNow;
        string[] names = [Taken(now, 60), Taken(now, 45)];

        BackupNames.Expired(names, now, Month).ShouldBe([Taken(now, 60)]);
    }

    private static string Taken(DateTimeOffset now, int daysAgo) => BackupNames.For(now.AddDays(-daysAgo));
}
