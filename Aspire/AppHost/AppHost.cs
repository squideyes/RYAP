var builder = DistributedApplication.CreateBuilder(args);

var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));

if (builder.ExecutionContext.IsPublishMode)
    Production(builder, repoRoot);
else
    Local(builder, repoRoot);

builder.Build().Run();

// Production is one Docker Compose project, "ryap", on the shared app-prod droplet.
// .github/workflows/deploy.yml runs "aspire do push" to build the image from the Dockerfile and
// push it to ghcr.io, then "aspire publish" to write aspire-output/docker-compose.yaml, the only
// file it copies to /srv/ryap. The secrets live beside it in docker-compose.override.yaml, which
// deploys never touch (see deploy/README.md).
static void Production(IDistributedApplicationBuilder builder, string repoRoot)
{
    const string Registry = "ghcr.io";
    const string Owner = "xriskbooks";
    const string Image = "ryap";
    const string WebPort = "8080";

    // The deploy workflow sets IMAGE_TAG to the commit it builds.
    var tag = builder.Configuration["IMAGE_TAG"] ?? "latest";

    builder.AddDockerComposeEnvironment("compose")
        .WithDashboard(enabled: false);

#pragma warning disable ASPIRECOMPUTE003, ASPIREPIPELINES003 // the registry and image-name APIs are still experimental
    var registry = builder.AddContainerRegistry("ghcr", Registry, Owner);

    builder.AddDockerfile("web", repoRoot, Path.Combine(repoRoot, "Dockerfile"))
        .WithContainerRegistry(registry)
        .WithRemoteImageName(Image)
        .WithRemoteImageTag(tag)
#pragma warning restore ASPIRECOMPUTE003, ASPIREPIPELINES003
        // The database, the crew's email wording and the site's keys: a named volume, so they
        // outlive every redeploy. Docker fills it from the image's /data the first time, which
        // makes it the app user's.
        .WithVolume("data", "/data")
        // app-prod only gets the Compose file, so write the values themselves rather than
        // ${...} placeholders for a .env file.
        .PublishAsDockerComposeService((_, service) =>
        {
            service.Image = $"{Registry}/{Owner}/{Image}:{tag}";
            service.Expose = [WebPort];
            service.Restart = "unless-stopped";
        });
}

// Locally: the site as a project, with Seq for logs and Mailpit to catch email. Seq and
// Mailpit run in containers, so they need Docker Desktop; the site runs without it.
static void Local(IDistributedApplicationBuilder builder, string repoRoot)
{
    var seq = builder.AddSeq("seq")
        .WithDataVolume();

    // Catches every email the site sends, for a look in its web inbox; nothing leaves the machine.
    var mailpit = builder.AddMailPit("mailpit");

    // A plain file under <repo>/.data (git-ignored), the same shape as on the droplet.
    var dataDirectory = Path.Combine(repoRoot, ".data");
    Directory.CreateDirectory(dataDirectory);

    var database = builder.AddSqlite("ryap", dataDirectory, "ryap.db");

    var web = builder.AddDotnetProject("web", Path.Combine(repoRoot, "Core", "RYAP.Web", "RYAP.Web.csproj"))
        .WithReference(database)
        .WithReference(seq)
        .WithReference(mailpit)
        .WithExternalHttpEndpoints();

    // Local email settings: the sender, like the test crew member crew@ryap.test
    // (appsettings.Development.json), is a made-up address Mailpit catches.
    web.WithEnvironment("Notifications__From", "R-You A Pirate <ahoy@ryap.test>")
        .WithEnvironment("Notifications__SiteUrl", web.GetEndpoint("https"));
}
