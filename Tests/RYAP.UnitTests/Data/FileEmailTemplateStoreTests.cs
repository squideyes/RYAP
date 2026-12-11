using RYAP.Core.Email;
using RYAP.Data;

namespace RYAP.UnitTests.Data;

public sealed class FileEmailTemplateStoreTests : IDisposable
{
    private static readonly EmailTemplate Custom = new("Yer joke be in, {{AuthorName}}", "Line one\n\nLine {{Question}}");

    private readonly string directory = Path.Combine(Path.GetTempPath(), "ryap-tests", Guid.NewGuid().ToString("N"));
    private readonly FileEmailTemplateStore store;

    public FileEmailTemplateStoreTests() => store = new FileEmailTemplateStore(directory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public async Task GetAsync_GivesTheDefaultUntilTheCrewChangesIt()
    {
        (await store.GetAsync(EmailKind.Approved, Token)).ShouldBe(EmailTemplates.Default(EmailKind.Approved));
        (await store.IsCustomAsync(EmailKind.Approved, Token)).ShouldBeFalse();
    }

    [Fact]
    public async Task SaveAsync_KeepsTheCrewsWording()
    {
        await store.SaveAsync(EmailKind.Approved, Custom, Token);

        (await new FileEmailTemplateStore(directory).GetAsync(EmailKind.Approved, Token)).ShouldBe(Custom);
        (await store.IsCustomAsync(EmailKind.Approved, Token)).ShouldBeTrue();
        (await store.GetAsync(EmailKind.Rejected, Token)).ShouldBe(EmailTemplates.Default(EmailKind.Rejected));
    }

    [Fact]
    public async Task ResetAsync_GoesBackToTheDefault()
    {
        await store.SaveAsync(EmailKind.Approved, Custom, Token);

        await store.ResetAsync(EmailKind.Approved, Token);

        (await store.GetAsync(EmailKind.Approved, Token)).ShouldBe(EmailTemplates.Default(EmailKind.Approved));
    }
}
