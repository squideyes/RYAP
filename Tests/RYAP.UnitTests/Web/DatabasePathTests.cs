using RYAP.Web;

namespace RYAP.UnitTests.Web;

public sealed class DatabasePathTests
{
    [Fact]
    public void Resolve_AnchorsARelativeFileToTheContentRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "ryap-tests", Guid.NewGuid().ToString("N"));

        try
        {
            var resolved = DatabasePath.Resolve("Data Source=.data/ryap.db", root);

            resolved.ShouldBe($"Data Source={Path.Combine(root, ".data", "ryap.db")}");
            Directory.Exists(Path.Combine(root, ".data")).ShouldBeTrue();
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_RequiresAConnectionString()
    {
        Should.Throw<InvalidOperationException>(() => DatabasePath.Resolve(null, Path.GetTempPath()));
    }
}
