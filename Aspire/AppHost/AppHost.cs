var builder = DistributedApplication.CreateBuilder(args);

// Seq runs in a container, so it needs Docker Desktop; the site runs without it.
var seq = builder.AddSeq("seq")
    .WithDataVolume()
    .ExcludeFromManifest();

// A plain file under <repo>/.data (git-ignored), the same shape as on the droplet.
var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
var dataDirectory = Path.Combine(repoRoot, ".data");
Directory.CreateDirectory(dataDirectory);

var database = builder.AddSqlite("ryap", dataDirectory, "ryap.db");

builder.AddDotnetProject("web", Path.Combine(repoRoot, "Core", "RYAP.Web", "RYAP.Web.csproj"))
    .WithReference(database)
    .WithReference(seq)
    .WithExternalHttpEndpoints();

builder.Build().Run();
