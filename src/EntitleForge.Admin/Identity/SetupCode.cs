using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

using EntitleForge.Keys;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// The one-time code that first-run setup asks for. It is written to a file only administrators of the server can read, so
/// creating the first Administrator takes access to the server, although the setup page itself opens from anywhere.
/// </summary>
/// <param name="dataDir">The admin data folder, where the file is written.</param>
/// <param name="logger">The logger. It is told where the file is, never the code.</param>
public sealed class SetupCode(string dataDir, ILogger<SetupCode> logger)
{
    /// <summary>
    /// The name of the file, in the data folder.
    /// </summary>
    public const string FileName = "entitleforge-setup.txt";

    private const int CodeBytes = 10; // 16 characters, far too many to guess

    private volatile byte[]? _code;

    /// <summary>
    /// The full path of the file.
    /// </summary>
    public string Location { get; } = Path.Combine(dataDir, FileName);

    /// <summary>
    /// Makes a new code and writes it to the file, replacing an earlier one.
    /// </summary>
    public void Create()
    {
        var code = RandomNumberGenerator.GetBytes(CodeBytes);

        // Always a new file: one that is already there could have been made by someone else, with permissions of their choice.
        File.Delete(Location);
        using (var file = OperatingSystem.IsWindows() ? CreateWindowsFile(Location) : CreateUnixFile(Location))
        {
            file.Write(Encoding.ASCII.GetBytes(Base32.Encode(code, groupSize: 4) + Environment.NewLine));
        }

        _code = code;
    }

    /// <summary>
    /// Checks a typed code. Upper or lower case, spaces and dashes don't matter.
    /// </summary>
    /// <param name="typed">The code as typed.</param>
    /// <returns>True when it is the current code. Always false when there is none.</returns>
    public bool Matches(string? typed) =>
        _code is { } code && Base32.TryDecode(typed, out var bytes) && CryptographicOperations.FixedTimeEquals(bytes, code);

    /// <summary>
    /// Ends the code and deletes the file, once there is an account.
    /// </summary>
    public void Delete()
    {
        _code = null;
        try
        {
            File.Delete(Location);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The code in it no longer works, so this is only untidy.
            logger.LogWarning("The used setup code file {Path} could not be deleted: {Error}", Location, ex.Message);
        }
    }

    [UnsupportedOSPlatform("windows")]
    private static FileStream CreateUnixFile(string path) => new(path, new FileStreamOptions
    {
        Mode = FileMode.CreateNew,
        Access = FileAccess.Write,
        UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
    });

    /// <summary>
    /// Creates the file with its own access list (SYSTEM, Administrators, this account), because the data folder may let
    /// other users read.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static FileStream CreateWindowsFile(string path)
    {
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var who in new[]
                 {
                     new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                     new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                     WindowsIdentity.GetCurrent().User!,
                 })
        {
            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, AccessControlType.Allow));
        }

        return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.Write | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
            FileShare.None, 4096, FileOptions.None, security);
    }
}
