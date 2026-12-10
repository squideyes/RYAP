var builder = DistributedApplication.CreateBuilder(args);

// Seq and Mailpit run in containers, so they need Docker Desktop; the site runs without it.
var seq = builder.AddSeq("seq")
    .WithDataVolume()
    .ExcludeFromManifest();

// Catches every email the site sends, for a look in its web inbox; nothing leaves the machine.
var mailpit = builder.AddMailPit("mailpit")
    .ExcludeFromManifest();

// A plain file under <repo>/.data (git-ignored), the same shape as on the droplet.
var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
var dataDirectory = Path.Combine(repoRoot, ".data");
Directory.CreateDirectory(dataDirectory);

var database = builder.AddSqlite("ryap", dataDirectory, "ryap.db");

var web = builder.AddDotnetProject("web", Path.Combine(repoRoot, "Core", "RYAP.Web", "RYAP.Web.csproj"))
    .WithReference(database)
    .WithReference(seq)
    .WithReference(mailpit)
    .WithExternalHttpEndpoints();

// Local email settings: the crew's inbox and the sender are made-up addresses Mailpit catches.
web.WithEnvironment("Notifications__To", "crew@ryap.test")
    .WithEnvironment("Notifications__From", "R-You A Pirate <ahoy@ryap.test>")
    .WithEnvironment("Notifications__SiteUrl", web.GetEndpoint("https"));

builder.Build().Run();
