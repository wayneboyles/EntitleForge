using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using EntitleForge.Products;
using EntitleForge.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EntitleForge.Hosting.Storage;

/// <summary>
/// Keeps the license in one encrypted file in a folder only the service account (and administrators) can read.
/// Writes go to a temp file first and are then renamed into place, so a crash never leaves a half-written file.
/// </summary>
public sealed class LicenseFileStore : ILicenseStore
{
    private const string FileName = "license.dat";
    private readonly IDataSealer _sealer;
    private readonly ILogger<LicenseFileStore> _logger;
    private readonly string _directory;
    private readonly Lock _ioLock = new();

    /// <summary>
    /// Creates the store for a product.
    /// </summary>
    /// <param name="sealer">Encrypts the file for this machine.</param>
    /// <param name="product">The product; its code names the folder.</param>
    /// <param name="options">Licensing settings, for <see cref="LicensingOptions.StoragePath"/>.</param>
    /// <param name="logger">The logger.</param>
    public LicenseFileStore(IDataSealer sealer, LicensedProduct product, IOptions<LicensingOptions> options, ILogger<LicenseFileStore> logger)
    {
        _sealer = sealer;
        _logger = logger;
        _directory = ResolveDirectory(options.Value.StoragePath, product.Code);
    }

    /// <summary>
    /// The full path of the license file.
    /// </summary>
    public string Location => Path.Combine(_directory, FileName);

    /// <summary>
    /// How the file is encrypted, for display.
    /// </summary>
    public string Protection => _sealer.Description;

    /// <summary>
    /// Reads and decrypts the license file.
    /// </summary>
    /// <returns>The stored license, or null when there is no file or it can't be read (copied, damaged, or the machine id changed).</returns>
    public StoredLicense? Load()
    {
        lock (_ioLock)
        {
            if (!File.Exists(Location))
            {
                return null;
            }

            try
            {
                var plaintext = _sealer.Unseal(File.ReadAllBytes(Location));
                return JsonSerializer.Deserialize(plaintext, LicenseStoreJson.Default.StoredLicense);
            }
            catch (Exception ex)
            {
                // Copied from another machine, damaged, or the machine id changed. Treat as not activated.
                _logger.LogWarning(ex, "License store at {Path} could not be read; the application will run unlicensed.", Location);
                return null;
            }
        }
    }

    /// <summary>
    /// Encrypts and writes the license file, creating a private folder for it when needed.
    /// </summary>
    /// <param name="license">The license state to store.</param>
    public void Save(StoredLicense license)
    {
        lock (_ioLock)
        {
            EnsureSecureDirectory();
            var data = _sealer.Seal(JsonSerializer.SerializeToUtf8Bytes(license, LicenseStoreJson.Default.StoredLicense));
            var temp = Location + ".tmp";

            var fileOptions = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.WriteThrough };
            if (!OperatingSystem.IsWindows())
            {
                fileOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            // A leftover temp file (or a link planted in its place) is removed rather than written through.
            if (File.Exists(temp) || new FileInfo(temp).LinkTarget is not null)
            {
                File.Delete(temp);
            }

            using (var fs = OperatingSystem.IsWindows() ? CreateWindowsFile(temp) : new FileStream(temp, fileOptions))
            {
                fs.Write(data);
            }

            File.Move(temp, Location, overwrite: true);
        }
    }

    /// <summary>
    /// Deletes the license file, if there is one.
    /// </summary>
    public void Delete()
    {
        lock (_ioLock)
        {
            if (File.Exists(Location))
            {
                File.Delete(Location);
            }
        }
    }

    /// <summary>
    /// Works out the folder the license file is kept in. The folder is named after the product code, so several licensed
    /// products on one server keep separate license files.
    /// </summary>
    /// <param name="configured">The configured folder (<see cref="LicensingOptions.StoragePath"/>), or null for the platform default.</param>
    /// <param name="productCode">The product code.</param>
    /// <returns>The full path of the folder.</returns>
    public static string ResolveDirectory(string? configured, string productCode)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured));
        }

        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), productCode);
        }

        // systemd sets STATE_DIRECTORY when the unit has StateDirectory= (it may hold several paths separated by ':').
        var state = Environment.GetEnvironmentVariable("STATE_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(state))
        {
            return state.Split(':')[0];
        }

        if (Environment.IsPrivilegedProcess)
        {
            return Path.Combine("/var/lib", productCode);
        }

        var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (string.IsNullOrWhiteSpace(dataHome))
        {
            dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        }

        return Path.Combine(dataHome, productCode);
    }

    private void EnsureSecureDirectory()
    {
        if (Directory.Exists(_directory))
        {
            WarnIfShared();
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            CreateWindowsDirectory(_directory);
        }
        else
        {
            Directory.CreateDirectory(_directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        _logger.LogInformation("Created license storage folder {Path}", _directory);
    }

    /// <summary>
    /// A folder that already existed (made by an installer, or a configured path) keeps its own permissions. The file is
    /// still locked down on its own; this only warns when others could replace files in the folder. Not checked on Windows.
    /// </summary>
    private void WarnIfShared()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var mode = File.GetUnixFileMode(_directory);
        if ((mode & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0)
        {
            _logger.LogWarning("License storage folder {Path} can be written by other accounts ({Mode}). Use a folder only the service account can write, such as systemd's StateDirectory=.", _directory, mode);
        }
    }

    /// <summary>
    /// Creates the folder with inheritance turned off: only SYSTEM, Administrators and the current account have access.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static void CreateWindowsDirectory(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        foreach (var who in PrivateAccounts())
        {
            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        }

        new DirectoryInfo(path).Create(security);
    }

    /// <summary>
    /// Creates the file with its own access list (SYSTEM, Administrators, this account), so it stays private even in a folder
    /// that lets other users read, such as one an installer made under %ProgramData% with the default permissions.
    /// DPAPI machine scope lets any local account decrypt, so who can read the file is what matters.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static FileStream CreateWindowsFile(string path)
    {
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var who in PrivateAccounts())
        {
            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, AccessControlType.Allow));
        }

        return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.Write | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
            FileShare.None, 4096, FileOptions.WriteThrough, security);
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<IdentityReference> PrivateAccounts()
    {
        yield return new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        yield return new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        if (WindowsIdentity.GetCurrent().User is { } me)
        {
            yield return me;
        }
    }
}
