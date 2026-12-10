using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace RYAP.IntegrationTests;

/// <summary>The real app over a fresh SQLite file of its own.</summary>
public sealed class RyapFactory(int contributionPermitLimit = 100, Action<IWebHostBuilder>? configure = null)
    : WebApplicationFactory<Program>
{
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), "ryap-it", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:ryap", $"Data Source={Path.Combine(directory, "ryap.db")}");
        builder.UseSetting("Contributions:PermitLimit", contributionPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        configure?.Invoke(builder);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        SqliteConnection.ClearAllPools();

        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
