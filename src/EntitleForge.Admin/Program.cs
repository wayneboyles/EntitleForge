using EntitleForge.Admin.Api;
using EntitleForge.Admin.Components;
using EntitleForge.Admin.Components.Account;
using EntitleForge.Admin.Data;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Identity;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Services;
using EntitleForge.Admin.Updates;
using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging.EventLog;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = PathUtils.GetContentRoot()
});

// Settings an installer keeps outside the app's folder. Must run before anything reads the settings.
ExternalSettings.Add(builder.Configuration, builder.Environment.ContentRootPath);

// Used by the Windows installer. Before anything below creates the data folder.
if (OperatingSystem.IsWindows() && args.Contains(WindowsDataFolder.Option))
{
    Environment.ExitCode = WindowsDataFolder.Run(PathUtils.FindDataPath(builder.Configuration, builder.Environment.ContentRootPath));
    return;
}

// Use systemd (Type=notify): reports "ready" once the database is migrated
// and Kestrel is listening.  A no-op elsewhere.
builder.Host.UseSystemd();

// Windows Service: answers the service manager's start and stop requests, and also logs to the
// Application event log.  A no-op elsewhere.
builder.Services.AddWindowsService(o => o.ServiceName = "EntitleForge");
if (WindowsServiceHelpers.IsWindowsService())
{
    // The installer registers this source. Without it the entries would be named after the project.
    builder.Services.Configure<EventLogSettings>(o =>
    {
        if (OperatingSystem.IsWindows())
        {
            o.SourceName = "EntitleForge";
        }
    });
}

// All admin state (database and Data Protection key ring) lives in one folder. Back it up.
var dataDir = PathUtils.GetDataPath(builder.Configuration, builder.Environment.ContentRootPath);

// Data protection
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("EntitleForge.Admin")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "dp-keys")));

if (OperatingSystem.IsWindows())
{
    dataProtection.ProtectKeysWithDpapi();
}

// Database path
var dbPath = Path.Combine(dataDir, "licenses.db");

// Database
builder.Services.AddDbContextFactory<AdminDbContext>(o => o.UseSqlite($"Data Source={dbPath}"));

// Add services to the container.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SigningKeyService>();
builder.Services.AddSingleton<ProductService>();
builder.Services.AddSingleton<LicenseIssuer>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddAdminIdentity();
builder.Services.AddSingleton(s => new SetupCode(dataDir, s.GetRequiredService<ILogger<SetupCode>>()));
builder.Services.AddLicenseApi(builder.Configuration);
builder.Services.AddCustomerPortal(builder.Configuration, dataDir, builder.Environment.ContentRootPath);
builder.Services.AddUpdateChecker(builder.Configuration);
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<UserAdminService>().EnsureRolesAsync();
}

// Recovery: EntitleForge.Admin --reset-admin <user> creates or resets an Administrator, then exits.
if (builder.Configuration["reset-admin"] is { Length: > 0 } resetUser)
{
    Environment.ExitCode = await ConsoleRecovery.ResetAdministratorAsync(app.Services, resetUser);
    return;
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var setupCode = app.Services.GetRequiredService<SetupCode>();
    if (await scope.ServiceProvider.GetRequiredService<UserAdminService>().AnyUsersAsync())
    {
        setupCode.Delete(); // left over when the first account was made with --reset-admin
    }
    else
    {
        setupCode.Create();
        app.Logger.LogWarning("No user accounts exist yet. Open /Account/Setup in a browser to create the first Administrator. "
            + "The setup code is in {Path}", setupCode.Location);
    }
}

app.UsePublicEndpointGuards();

// The API answers with JSON problem details; the portal and the admin UI each with their own error and not-found pages.
static bool IsApi(HttpContext context) =>
    context.Request.Path.StartsWithSegments("/api");

// API error handling
app.UseWhen(IsApi, api => api.UseExceptionHandler());

// User Portal error handling
app.UseWhen(PortalSetup.IsPortal, portal =>
{
    if (!app.Environment.IsDevelopment())
    {
        portal.UseExceptionHandler("/portal/error", createScopeForErrors: true);
    }

    portal.UseStatusCodePagesWithReExecute("/portal/not-found", createScopeForStatusCodePages: true);
});

// Web Admin error handling
app.UseWhen(ctx => !IsApi(ctx) && !PortalSetup.IsPortal(ctx), ui =>
{
    if (!app.Environment.IsDevelopment())
    {
        ui.UseExceptionHandler("/Error", createScopeForErrors: true);
    }

    ui.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
});

app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

app.UseAntiforgery();

app.MapHealthChecks("/healthz").AllowAnonymous();

app.MapStaticAssets();

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// The public website is a separate app (EntitleForge.Public), so the root goes straight to the dashboard.
app.MapGet("/", () => Results.LocalRedirect(ReturnUrl.Dashboard)).AllowAnonymous().ExcludeFromDescription();

app.MapAccountEndpoints();

app.MapLicenseApi();

app.MapLicenseCheck();

app.MapPortalEndpoints();

app.MapOpenApi().RequireAuthorization(Policies.ManageApiKeys);

app.Logger.LogInformation("EntitleForge data folder: {Path}", dataDir);

var portalOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<PortalOptions>>().Value;
if (portalOptions.Enabled && string.IsNullOrWhiteSpace(portalOptions.PublicUrl))
{
    app.Logger.LogWarning("Portal:PublicUrl is not set: customer portal sign-in emails contain only the code, without a link");
}

if (string.IsNullOrWhiteSpace(app.Configuration["Email:Smtp:Host"]))
{
    app.Logger.LogWarning(
        "No SMTP server is set (Email:Smtp:Host): customer portal emails are written to {Folder} instead of sent", 
        app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value.PickupDirectory
    );
}

app.Run();