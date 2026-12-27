using System.Runtime.InteropServices;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Utils;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.Systemd;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Status;

/// <summary>
/// Looks up where the app keeps its files and what it runs on. It never reads what is in the files.
/// </summary>
/// <param name="paths">The app's folders.</param>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="email">Where unsent mail goes.</param>
public sealed class ServerStatusService(AppPaths paths, IDbContextFactory<AdminDbContext> dbFactory, IOptions<EmailOptions> email)
{
    // Everything, also hidden files, but no links: they could lead out of the folder or in circles.
    private static readonly EnumerationOptions AllFiles = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    /// <summary>
    /// Looks everything up.
    /// </summary>
    /// <returns>The status at this moment.</returns>
    public Task<ServerStatus> GetAsync() => Task.Run(async () =>
    {
        var inContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
        return new ServerStatus(
            AppVersion.Current,
            $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})",
            RuntimeInformation.FrameworkDescription,
            inContainer ? "Container"
                : WindowsServiceHelpers.IsWindowsService() ? "Windows service"
                : SystemdHelpers.IsSystemdService() ? "systemd service"
                : "Console",
            OperatingSystem.IsWindows() ? $@"{Environment.UserDomainName}\{Environment.UserName}" : Environment.UserName,
            inContainer,
            FreeSpace(paths.DataFolder),
            [
                Folder("Data folder", "Everything to back up: the database, the encryption keys and unsent mail.", paths.DataFolder, mustWrite: true),
                await DatabaseAsync(),
                Folder("Encryption keys", "Needed to read the signing keys and the passwords in the settings. Always back it up with the database.", paths.EncryptionKeys, mustWrite: true),
                Folder("Unsent mail", "Emails are written here while SMTP is off. Created when it is first needed.", email.Value.PickupDirectory!, mustWrite: true),
                Folder("App folder", "The installed program. Updates replace it.", paths.AppFolder, mustWrite: false),
                SettingsFile(),
            ]);
    });

    private static PathStatus Folder(string name, string description, string path, bool mustWrite)
    {
        var exists = Directory.Exists(path);
        return new PathStatus(name, description, path, exists, exists && CanWriteFolder(path), mustWrite, exists ? FolderSize(path) : null);
    }

    private PathStatus SettingsFile()
    {
        var file = new FileInfo(paths.SettingsFile);
        return new PathStatus("Settings file", "Settings that are needed before the database is open, such as addresses and ports.",
            file.FullName, file.Exists, file.Exists && CanWriteFile(file.FullName), false, file.Exists ? file.Length : null);
    }

    private async Task<PathStatus> DatabaseAsync()
    {
        var exists = File.Exists(paths.Database);
        // Recent changes can still be in the "-wal" file.
        var size = new[] { paths.Database, paths.Database + "-wal" }.Select(p => new FileInfo(p)).Where(f => f.Exists).Sum(f => f.Length);
        return new PathStatus("Database", "Products, customers, licenses, users and settings.", paths.Database, exists,
            exists && await CanWriteDatabaseAsync(), true, exists ? size : null);
    }

    // Asks SQLite. Never open the database file directly: on Linux, closing it would drop SQLite's own locks on it.
    private async Task<bool> CanWriteDatabaseAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(); // takes the write lock
            await transaction.RollbackAsync();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static bool CanWriteFolder(string path)
    {
        try
        {
            using var probe = new FileStream(Path.Combine(path, $".entitleforge-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool CanWriteFile(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static long FolderSize(string path)
    {
        long total = 0;
        foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", AllFiles))
        {
            try
            {
                total += file.Length;
            }
            catch (IOException)
            {
                // Deleted since it was listed.
            }
        }

        return total;
    }

    private static long? FreeSpace(string path)
    {
        try
        {
            return new DriveInfo(path).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null; // such as a network folder on Windows
        }
    }
}
