using System.Globalization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Rewrite;
using RYAP.Core;
using RYAP.Core.Backups;
using RYAP.Core.Email;
using RYAP.Data;
using RYAP.Data.Backups;
using RYAP.Web;
using RYAP.Web.Admin;
using RYAP.Web.Api;
using RYAP.Web.Backups;
using RYAP.Web.Components;
using RYAP.Web.Contact;
using RYAP.Web.Crew;
using RYAP.Web.Moderation;
using RYAP.Web.Notifications;
using RYAP.Web.Ratings;
using RYAP.Web.Seen;
using RYAP.Web.Tellers;
using Serilog;
using Serilog.Events;

if (CrewCommand.Matches(args))
    return await CrewCommand.RunAsync(args, Console.In, Console.Out);

var isModeration = ModerationCommand.Matches(args);
var isBackup = BackupCommand.Matches(args);

var builder = WebApplication.CreateBuilder(isModeration || isBackup ? [] : args);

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
builder.Services.AddSingleton<IValidator<ContactMessage>, ContactMessageValidator>();
builder.Services.AddScoped<IJokeService, ServerJokeService>();

// Email: Resend in production; locally, Aspire's Mailpit catches everything over SMTP.
var smtp = SmtpConnection.Parse(builder.Configuration.GetConnectionString("mailpit"));

builder.Services.AddOptions<NotificationOptions>()
    .Bind(builder.Configuration.GetSection(NotificationOptions.Section))
    .Configure(options => options.Smtp ??= smtp);
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<ModerationLinks>();
builder.Services.AddSingleton<ConfirmationLinks>();
builder.Services.AddSingleton<TellerCookies>();
builder.Services.AddSingleton<JokeEmails>();
builder.Services.AddSingleton<IEmailTemplateStore>(services =>
    new FileEmailTemplateStore(Path.Combine(DataDirectory(services), "email-templates")));
builder.Services.AddHostedService<EmailNotifier>();

if (smtp is not null)
{
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
    {
        client.BaseAddress = ResendEmailSender.BaseAddress;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("RYAP/1.0");
    });
}

builder.Services.AddScoped<JokeModerator>();
builder.Services.AddSingleton<ContactEmails>();
builder.Services.AddScoped<IContactService, ServerContactService>();

// Ratings: a signed voter cookie per browser, and a keyed fingerprint of its network.
builder.Services.AddSingleton<VoterCookies>();
builder.Services.AddSingleton(services =>
    NetworkFingerprint.FromKeyFile(Path.Combine(DataDirectory(services), "keys", "network.key")));

// The crew: a preset roster signs in with a name and password to moderate jokes.
builder.Services.AddOptions<CrewOptions>().Bind(builder.Configuration.GetSection(CrewOptions.Section));
builder.Services.AddSingleton<IPasswordHasher<CrewMember>, PasswordHasher<CrewMember>>();
builder.Services.AddSingleton<CrewRoster>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "ryap-crew";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/crew/login";
        options.AccessDeniedPath = "/crew/login";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

// Behind the droplet's proxy: believe X-Forwarded-For/-Proto only from the proxies named in settings.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    TrustedProxies.Configure(options, builder.Configuration.GetSection(TrustedProxies.Section)));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    AddPerIpPolicy(options, JokeEndpoints.ContributionPolicy, builder.Configuration.GetSection("Contributions"), 5, 10);
    AddPerIpPolicy(options, JokeEndpoints.RatingPolicy, builder.Configuration.GetSection("Ratings"), 60, 10);
    AddPerIpPolicy(options, ContactEndpoints.MessagePolicy, builder.Configuration.GetSection("Messages"), 3, 60);
});

// Backups: a zip of the database and the crew's email wording to a Spaces bucket every night.
builder.Services.AddOptions<BackupOptions>().Bind(builder.Configuration.GetSection(BackupOptions.Section));

if (builder.Configuration.GetSection(BackupOptions.Section).Get<BackupOptions>() is { IsConfigured: true } backups)
{
    builder.Services.AddSingleton<IBackupStore>(_ => new SpacesBackupStore(
        SpacesBackupStore.CreateClient(backups.ServiceUrl!, backups.AccessKey!, backups.SecretKey!),
        backups.Bucket!, backups.Prefix));
    builder.Services.AddSingleton<DatabaseBackup>();
}

builder.Services.AddHostedService<BackupService>();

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

if (isBackup)
    return await BackupCommand.RunAsync(app.Services.GetService<DatabaseBackup>(), Console.Out, CancellationToken.None);

// First, so everything after it (rate limits, sign-in throttle, rating networks) sees the visitor.
app.UseForwardedHeaders();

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

// The proxy and the uptime monitor call /alive every few seconds: keep those out of the log.
app.UseSerilogRequestLogging(options => options.GetLevel = (context, _, error) =>
    error is null && context.Request.Path.StartsWithSegments("/alive", StringComparison.OrdinalIgnoreCase)
        && context.Response.StatusCode < 500
        ? LogEventLevel.Verbose
        : context.Response.StatusCode >= 500 || error is not null ? LogEventLevel.Error : LogEventLevel.Information);
app.UseRateLimiter();

// Page views hand out the voter cookie; the rating API only reads it.
app.Use((context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method)
        && !Path.HasExtension(context.Request.Path.Value)
        && !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        && !context.Request.Path.StartsWithSegments("/_framework", StringComparison.OrdinalIgnoreCase))
    {
        context.RequestServices.GetRequiredService<VoterCookies>().EnsureIssued(context);
    }

    return next(context);
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapJokeEndpoints();
app.MapContactEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(RYAP.Web.Client._Imports).Assembly);

app.MapDefaultEndpoints();

await app.RunAsync();

return 0;

static string DataDirectory(IServiceProvider services) =>
    Path.GetDirectoryName(services.GetRequiredService<SqliteConnectionFactory>().DataSource)!;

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
