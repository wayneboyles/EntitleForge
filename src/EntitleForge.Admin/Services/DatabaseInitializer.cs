using EntitleForge.Admin.Data;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Services;

/// <summary>
/// Applies EF migrations at startup.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
public sealed class DatabaseInitializer(IDbContextFactory<AdminDbContext> dbFactory)
{
    /// <summary>
    /// Applies pending migrations, creating the database if it does not exist.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async Task InitializeAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }
}
