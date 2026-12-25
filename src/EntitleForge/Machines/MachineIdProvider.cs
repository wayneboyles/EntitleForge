using System.Runtime.Versioning;

namespace EntitleForge.Machines;

/// <summary>
/// Reads the OS-level installation identifier for the current machine.
/// </summary>
public static class MachineIdProvider
{
    /// <summary>
    /// Gets this machine's id for one product.
    /// </summary>
    /// <param name="productScope">The product code, so each product sees a different id on the same machine.</param>
    /// <returns>The id, where it came from and whether it is stable.</returns>
    public static MachineIdResult GetCurrent(string productScope)
    {
        var (raw, source, stable) = ReadRawIdentifier();
        return new MachineIdResult(MachineId.FromRaw(raw, productScope), source, stable);
    }

    private static (string Raw, string Source, bool Stable) ReadRawIdentifier()
    {
        if (OperatingSystem.IsWindows())
        {
            var guid = ReadWindowsMachineGuid();
            if (!string.IsNullOrWhiteSpace(guid))
            {
                return (guid, "Windows MachineGuid", true);
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            foreach (var path in new[] { "/etc/machine-id", "/var/lib/dbus/machine-id" })
            {
                try
                {
                    var id = File.Exists(path) ? File.ReadAllText(path).Trim() : null;
                    if (!string.IsNullOrEmpty(id))
                    {
                        return (id, path, true);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // Last resort (e.g. minimal containers): the hostname. Not stable across rebuilds.
        return (Environment.MachineName, "Hostname (fallback)", false);
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadWindowsMachineGuid()
    {
        // Always read the 64-bit view, so 32-bit and 64-bit processes see the same value.
        using var hklm = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64);
        using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        return key?.GetValue("MachineGuid") as string;
    }
}
