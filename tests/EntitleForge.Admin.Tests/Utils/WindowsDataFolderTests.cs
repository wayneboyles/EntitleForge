using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;

using EntitleForge.Admin.Utils;

namespace EntitleForge.Admin.Tests.Utils;

/// <summary>
/// Tests for <see cref="WindowsDataFolder"/>'s check of who made a folder. Setting the permissions needs an administrator, so
/// that part is only tested with the installer.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsDataFolderTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("entitleforge-folder-");

    /// <summary>
    /// Whether these tests can run.
    /// </summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    /// Deletes the test's files.
    /// </summary>
    public void Dispose() => _root.Delete(recursive: true);

    /// <summary>
    /// A folder is accepted when trusted accounts own all of it, whether it exists yet or not.
    /// </summary>
    [Fact(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    public void A_folder_of_trusted_accounts_is_accepted()
    {
        File.WriteAllText(Path.Combine(_root.CreateSubdirectory("sub").FullName, "file"), "");

        WindowsDataFolder.CheckTrusted(_root, OwnersOf(_root));
        WindowsDataFolder.CheckTrusted(new DirectoryInfo(Path.Combine(_root.FullName, "new")), OwnersOf(_root));
    }

    /// <summary>
    /// A folder that somebody else made is refused, and the message says which one.
    /// </summary>
    [Fact(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    public void A_folder_of_another_account_is_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => WindowsDataFolder.CheckTrusted(_root, [WindowsDataFolder.Service]));

        Assert.Contains(_root.FullName, error.Message);
    }

    /// <summary>
    /// A link is refused, also deep inside the folder and when its owner is trusted.
    /// </summary>
    [Fact(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    public void A_link_is_refused()
    {
        var link = Path.Combine(_root.CreateSubdirectory("sub").FullName, "link");
        var target = _root.CreateSubdirectory("target").FullName;
        // A junction, because a symbolic link needs an administrator.
        using (var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true })!)
        {
            process.WaitForExit();
        }

        var error = Assert.Throws<InvalidOperationException>(() => WindowsDataFolder.CheckTrusted(_root, OwnersOf(_root)));

        Assert.Contains(link, error.Message);
    }

    // The accounts that own the test's folder and those above it.
    private static HashSet<SecurityIdentifier> OwnersOf(DirectoryInfo folder)
    {
        HashSet<SecurityIdentifier> owners = [WindowsIdentity.GetCurrent().User!];
        for (var current = folder; current.Parent is not null; current = current.Parent)
        {
            owners.Add((SecurityIdentifier)current.GetAccessControl().GetOwner(typeof(SecurityIdentifier))!);
        }

        return owners;
    }
}
