using System.Globalization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Rewrite;
using RYAP.Core;
using RYAP.Data;
using RYAP.Web;
using RYAP.Web.Admin;
using RYAP.Web.Api;
using RYAP.Web.Components;
using RYAP.Web.Notifications;
using Serilog;

var isModeration = ModerationCommand.Matches(args);

var builder = WebApplication.CreateBuilder(isModeration ? [] : args);

// Serilog owns the console; this leaves only the OpenTelemetry logger that ServiceDefaults adds.
builder.Logging.ClearProviders();

builder.AddServiceDefaults();

// Serilog formats and filters; writeToProviders hands events on to the OpenTelemetry
// logger from ServiceDefaults, so logs still reach the Aspire dashboard.
builder.Services.AddSerilog(
    (services, logger) =>
    {
        logger.ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);

        if (builder.Configuration.GetConnectionString("seq") is { Length: > 0 } seqUrl)
            logger.WriteTo.Seq(seqUrl, formatProvider: CultureInfo.InvariantCulture);
    },
    writeToProviders: true);

builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddProblemDetails();

builder.Services.AddRyapData(services => DatabasePath.Resolve(
    services.GetRequiredService<IConfiguration>().GetConnectionString("ryap"),
    services.GetRequiredService<IWebHostEnvironment>().ContentRootPath));

// Keys for antiforgery and the moderation links live beside the database, so they
// survive restarts and redeploys (the container keeps /data on a volume).
builder.Services.AddDataProtection().SetApplicationName("RYAP");
builder.Services.AddOptions<KeyManagementOptions>()
    .Configure<SqliteConnectionFactory, ILoggerFactory>((options, database, loggers) =>
        options.XmlRepository = new FileSystemXmlRepository(
            new DirectoryInfo(Path.Combine(Path.GetDirectoryName(database.DataSource)!, "keys")),
            loggers));

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IValidator<Contribution>, ContributionValidator>();
builder.Services.AddSingleton<IValidator<RatingRequest>, RatingRequestValidator>();
builder.Services.AddScoped<IJokeService, ServerJokeService>();

builder.Services.AddOptions<NotificationOptions>()
    .Bind(builder.Configuration.GetSection(NotificationOptions.Section));
builder.Services.AddSingleton<NewJokeQueue>();
builder.Services.AddSingleton<ModerationLinks>();
builder.Services.AddHostedService<NewJokeNotifier>();
builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
{
    client.BaseAddress = ResendEmailSender.BaseAddress;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("RYAP/1.0");
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    AddPerIpPolicy(options, JokeEndpoints.ContributionPolicy, builder.Configuration.GetSection("Contributions"), 5, 10);
    AddPerIpPolicy(options, JokeEndpoints.RatingPolicy, builder.Configuration.GetSection("Ratings"), 60, 1);
});

var app = builder.Build();

await app.Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);

if (isModeration)
{
    return await ModerationCommand.RunAsync(
        args,
        app.Services.GetRequiredService<IJokeRepository>(),
        app.Services.GetRequiredService<TimeProvider>(),
        Console.Out,
        CancellationToken.None);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// Links into the 2016 MVC site (/Home/About etc.) keep working.
app.UseRewriter(new RewriteOptions()
    .AddRedirect("(?i)^home(/index)?/?$", "/", StatusCodes.Status301MovedPermanently)
    .AddRedirect("(?i)^home/contribute/?$", "/contribute", StatusCodes.Status301MovedPermanently)
    .AddRedirect("(?i)^home/about/?$", "/about", StatusCodes.Status301MovedPermanently));

// Friendly HTML error pages for people; the API keeps its own status codes (429, 409...).
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.Use((context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        && context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
    {
        statusCodePages.Enabled = false;
    }

    return next(context);
});
app.UseHttpsRedirection();
app.UseSerilogRequestLogging();
app.UseRateLimiter();

app.MapStaticAssets();
app.MapJokeEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(RYAP.Web.Client._Imports).Assembly);

app.MapDefaultEndpoints();

await app.RunAsync();

return 0;

static void AddPerIpPolicy(
    RateLimiterOptions options, string name, IConfigurationSection limits,
    int defaultPermits, int defaultWindowMinutes) =>
    options.AddPolicy(name, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limits.GetValue("PermitLimit", defaultPermits),
                Window = TimeSpan.FromMinutes(limits.GetValue("WindowMinutes", defaultWindowMinutes)),
                QueueLimit = 0
            }));

public partial class Program;
