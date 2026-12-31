using System.Diagnostics;
using System.Runtime.Versioning;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Says why a step of the Windows installer failed. The installer itself can only show that it did.
/// </summary>
[SupportedOSPlatform("windows")]
public static class InstallerLog
{
    private const string EventSource = "EntitleForge";

    /// <summary>
    /// Writes to the installer's own log and to the Application event log.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    public static void Error(string message)
    {
        Console.Error.WriteLine(message);
        try
        {
            EventLog.WriteEntry(EventSource, message, EventLogEntryType.Error);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Security.SecurityException)
        {
            // The installer's own log has the message too.
        }
    }
}
