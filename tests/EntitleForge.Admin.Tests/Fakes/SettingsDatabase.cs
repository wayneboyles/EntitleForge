using EntitleForge.Admin.Data;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Settings;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Fakes;

/// <summary>
/// An in-memory database with the services that use the settings in it.
/// </summary>
internal sealed class SettingsDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly List<ServiceProvider> _providers = [];

    private SettingsDatabase()
    {
    }

    /// <summary>
    /// Gets the services, which all use the same encryption keys.
    /// </summary>
    public IServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Gets the settings store.
    /// </summary>
    public SettingsStore Store => Services.GetRequiredService<SettingsStore>();

    /// <summary>
    /// Creates the database.
    /// </summary>
    /// <param name="pickupFolder">Where mail goes while SMTP is off.</param>
    /// <returns>The empty database.</returns>
    public static async Task<SettingsDatabase> CreateAsync(string? pickupFolder = null)
    {
        var database = new SettingsDatabase();
        await database._connection.OpenAsync();
        database.Services = database.WithNewKeys(pickupFolder);
        await using var db = await database.Services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync();
        await db.Database.MigrateAsync();
        return database;
    }

    /// <summary>
    /// Creates services for the same database with other encryption keys, as after a restore without "dp-keys".
    /// </summary>
    /// <param name="pickupFolder">Where mail goes while SMTP is off.</param>
    /// <returns>The services.</returns>
    public IServiceProvider WithNewKeys(string? pickupFolder = null)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>()
            .AddDbContextFactory<AdminDbContext>(o => o.UseSqlite(_connection))
            .Configure<EmailOptions>(o => o.PickupDirectory = pickupFolder)
            .AddSingleton<SettingsStore>()
            .AddSingleton<EmailSettingsService>()
            .AddSingleton<IEmailSender, EmailSender>()
            .BuildServiceProvider();
        _providers.Add(services);
        return services;
    }

    /// <summary>
    /// Reads what is really stored for a section.
    /// </summary>
    /// <param name="section">The section's name.</param>
    /// <returns>The JSON in the database.</returns>
    public async Task<string> ReadJsonAsync(string section)
    {
        await using var db = await Services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync();
        return (await db.Settings.AsNoTracking().SingleAsync(s => s.Name == section)).Json;
    }

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        await _connection.DisposeAsync();
    }
}
