using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// <c>EntitleForge.Admin --prepare-data-folder</c>: creates the data folder so that only SYSTEM, Administrators and the
/// service can open it. The Windows installer runs it, as SYSTEM, before it starts the service for the first time.
/// </summary>
/// <remarks>
/// Any user can create folders in C:\ProgramData, and the owner of a folder can always get back into it. So a folder that
/// somebody else made is refused: it could give them the signing keys, or hold a database with an account of theirs.
/// </remarks>
[SupportedOSPlatform("windows")]
public static class WindowsDataFolder
{
    /// <summary>
    /// The command line option.
    /// </summary>
    public const string Option = "--prepare-data-folder";

    private const string EventSource = "EntitleForge";

    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    // Windows itself: it owns C:\Program Files and some other system folders.
    private static readonly SecurityIdentifier TrustedInstaller =
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");

    /// <summary>
    /// The service's account, NT SERVICE\EntitleForge. Windows derives it from the service's name, so it is the same on every
    /// computer: "sc.exe showsid EntitleForge" shows it.
    /// </summary>
    public static SecurityIdentifier Service { get; } = new("S-1-5-80-2974192161-1889753211-790379962-4142491759-3578981600");

    /// <summary>
    /// Runs the command. The installer can only show that it failed, so the reason also goes to the Application event log.
    /// </summary>
    /// <param name="path">The data folder.</param>
    /// <returns>The process exit code: 0 on success, 1 on failure.</returns>
    public static int Run(string path)
    {
        try
        {
            Prepare(path, [System, Administrators, TrustedInstaller, Service]);
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            var message = $"EntitleForge was not installed. {ex.Message}";
            Console.Error.WriteLine(message);
            try
            {
                EventLog.WriteEntry(EventSource, message, EventLogEntryType.Error);
            }
            catch (Exception logError) when (logError is InvalidOperationException or ArgumentException or global::System.Security.SecurityException)
            {
                // The installer's own log has the message too.
            }

            return 1;
        }
    }

    /// <summary>
    /// Creates the folder, or takes over one that only trusted accounts could have made.
    /// </summary>
    /// <param name="path">The data folder.</param>
    /// <param name="trusted">The accounts that may own it, the folders above it, and everything in it.</param>
    /// <exception cref="InvalidOperationException">Something belongs to another account, or is a link.</exception>
    public static void Prepare(string path, IReadOnlyCollection<SecurityIdentifier> trusted)
    {
        var folder = new DirectoryInfo(path);
        CheckTrusted(folder, trusted);

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(Administrators);
        Allow(security, System, FileSystemRights.FullControl);
        Allow(security, Administrators, FileSystemRights.FullControl);
        Allow(security, Service, FileSystemRights.Modify);

        folder.Refresh();
        if (folder.Exists)
        {
            folder.SetAccessControl(security);
        }
        else
        {
            folder.Create(security);
        }

        // Again, now that nobody else can add anything: a file may have been slipped in since the first check.
        CheckTrusted(folder, trusted);
    }

    /// <summary>
    /// Checks the folder, the folders above it, and everything in it.
    /// </summary>
    /// <param name="folder">The folder. It need not exist.</param>
    /// <param name="trusted">The accounts that may own them.</param>
    /// <exception cref="InvalidOperationException">Something belongs to another account, or is a link.</exception>
    public static void CheckTrusted(DirectoryInfo folder, IReadOnlyCollection<SecurityIdentifier> trusted)
    {
        // The owner of any folder above could swap this one for another. The root of the drive can't be swapped.
        for (var current = folder; current.Parent is not null; current = current.Parent)
        {
            current.Refresh();
            if (current.Exists)
            {
                CheckItem(current, trusted);
            }
        }

        if (folder.Exists)
        {
            CheckContents(folder, trusted);
        }
    }

    private static void CheckContents(DirectoryInfo folder, IReadOnlyCollection<SecurityIdentifier> trusted)
    {
        // Each folder is checked before it is opened, so a link is never followed.
        foreach (var item in folder.EnumerateFileSystemInfos())
        {
            CheckItem(item, trusted);
            if (item is DirectoryInfo child)
            {
                CheckContents(child, trusted);
            }
        }
    }

    private static void CheckItem(FileSystemInfo item, IReadOnlyCollection<SecurityIdentifier> trusted)
    {
        if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidOperationException($"'{item.FullName}' is a link to another place. Remove it and install again.");
        }

        FileSystemSecurity security = item is DirectoryInfo directory
            ? directory.GetAccessControl(AccessControlSections.Owner)
            : ((FileInfo)item).GetAccessControl(AccessControlSections.Owner);
        var owner = (SecurityIdentifier)security.GetOwner(typeof(SecurityIdentifier))!;
        if (!trusted.Contains(owner))
        {
            throw new InvalidOperationException($"'{item.FullName}' belongs to {NameOf(owner)}, who could keep access to the licenses and "
                + "signing keys. Look at what it is, move it away and install again.");
        }
    }

    private static string NameOf(SecurityIdentifier sid)
    {
        try
        {
            return sid.Translate(typeof(NTAccount)).Value;
        }
        catch (Exception ex) when (ex is IdentityNotMappedException or SystemException)
        {
            return sid.Value;
        }
    }

    private static void Allow(DirectorySecurity security, SecurityIdentifier who, FileSystemRights rights) =>
        security.AddAccessRule(new FileSystemAccessRule(who, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
}
