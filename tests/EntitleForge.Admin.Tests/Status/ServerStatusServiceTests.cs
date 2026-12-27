using EntitleForge.Admin.Data;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Status;
using EntitleForge.Admin.Utils;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Tests.Status;

/// <summary>
/// Tests for <see cref="ServerStatusService"/>, with real files.
/// </summary>
public sealed class ServerStatusServiceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("entitleforge-tests-").FullName;

    /// <summary>
    /// Deletes the files.
    /// </summary>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>
    /// Each location is listed with its full path, and looking leaves nothing behind.
    /// </summary>
    [Fact]
    public async Task It_lists_where_the_files_are()
    {
        var ct = TestContext.Current.CancellationToken;
        var paths = new AppPaths(_root, AppContext.BaseDirectory, Path.Combine(_root, "missing.json"));
        Directory.CreateDirectory(paths.EncryptionKeys);
        await File.WriteAllTextAsync(Path.Combine(paths.EncryptionKeys, "key.xml"), "12345", ct);
        await using var services = new ServiceCollection()
            .AddDbContextFactory<AdminDbContext>(o => o.UseSqlite($"Data Source={paths.Database}"))
            .BuildServiceProvider();
        var factory = services.GetRequiredService<IDbContextFactory<AdminDbContext>>();
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            await db.Database.MigrateAsync(ct);
        }

        var outbox = Path.Combine(_root, "mail-outbox");
        var status = await new ServerStatusService(paths, factory, Options.Create(new EmailOptions { PickupDirectory = outbox })).GetAsync();

        Assert.True(status.FreeBytes > 0);
        Assert.All(status.Paths, p => Assert.True(Path.IsPathFullyQualified(p.Path)));
        var byPath = status.Paths.ToDictionary(p => p.Path);
        Assert.True(byPath[_root] is { Exists: true, CanWrite: true });
        Assert.True(byPath[paths.Database] is { Exists: true, CanWrite: true, SizeBytes: > 0 });
        Assert.Equal(5, byPath[paths.EncryptionKeys].SizeBytes);
        Assert.True(byPath[outbox] is { Exists: false, CanWrite: false, SizeBytes: null });
        Assert.False(byPath[paths.SettingsFile].Exists);
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
        Assert.False(Directory.Exists(outbox));
    }
}
