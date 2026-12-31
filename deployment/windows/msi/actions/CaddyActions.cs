using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

using EntitleForge.Admin.Caddy;

using WixToolset.Dtf.WindowsInstaller;

namespace EntitleForge.SetupActions;

/// <summary>
/// The code behind the Caddy page of the Windows installer, and the question on removal. It only asks and checks: the app itself
/// installs and removes Caddy, see CaddySetup.
/// </summary>
public static class CaddyActions
{
    /// <summary>
    /// Checks the page before setup goes on. Puts what is wrong in CADDYERROR.
    /// </summary>
    /// <param name="session">The running setup.</param>
    /// <returns>Always success, because a mistake must not end setup.</returns>
    [CustomAction]
    public static ActionResult CheckCaddyPage(Session session)
    {
        foreach (var property in new[] { "CADDYNAME", "CADDYCERTIFICATE", "CADDYKEY" })
        {
            session[property] = session[property].Trim().Trim('"');
        }

        session["CADDYERROR"] = session["INSTALLCADDY"] == "1" ? FindProblem(session) ?? "" : "";
        return ActionResult.Success;
    }

    /// <summary>
    /// Lets the user choose the certificate file.
    /// </summary>
    /// <param name="session">The running setup.</param>
    /// <returns>Always success.</returns>
    [CustomAction]
    public static ActionResult BrowseCertificate(Session session) =>
        Browse(session, "CADDYCERTIFICATE", "Choose the certificate", "Certificates (*.pem;*.crt;*.cer)|*.pem;*.crt;*.cer|All files (*.*)|*.*");

    /// <summary>
    /// Lets the user choose the certificate's key file.
    /// </summary>
    /// <param name="session">The running setup.</param>
    /// <returns>Always success.</returns>
    [CustomAction]
    public static ActionResult BrowseKey(Session session) =>
        Browse(session, "CADDYKEY", "Choose the certificate's key", "Keys (*.pem;*.key)|*.pem;*.key|All files (*.*)|*.*");

    /// <summary>
    /// Asks on removal whether Caddy goes too. Windows Settings removes programs without showing any of setup's pages, so this
    /// can't be a page. A silent removal keeps Caddy unless REMOVECADDY=1.
    /// </summary>
    /// <param name="session">The running setup.</param>
    /// <returns>Always success: an unanswered question keeps Caddy.</returns>
    [CustomAction]
    public static ActionResult AskRemoveCaddy(Session session)
    {
        using var question = new Record(0);
        question[0] = "Also remove Caddy, the web server that EntitleForge's setup installed?\r\n\r\n"
            + "Choose No if it also serves other sites. Caddy then stays, without the EntitleForge site.";
        var answer = session.Message(InstallMessage.User | (InstallMessage)((int)MessageBoxButtons.YesNo | (int)MessageBoxIcon.Question | (int)MessageBoxDefaultButton.Button2), question);
        session["REMOVECADDY"] = answer == MessageResult.Yes ? "1" : "";
        return ActionResult.Success;
    }

    private static string? FindProblem(Session session)
    {
        var ownCertificate = session["CADDYOWNCERTIFICATE"] == "1";
        if (PublicName.FindProblem(session["CADDYNAME"], ownCertificate) is { } problem)
        {
            return problem;
        }

        if (ownCertificate)
        {
            if (FindFileProblem(session["CADDYCERTIFICATE"], "CERTIFICATE", "certificate") is { } certificate)
            {
                return certificate;
            }

            if (FindFileProblem(session["CADDYKEY"], "PRIVATE KEY", "certificate's key") is { } key)
            {
                return key;
            }
        }

        if (session["CADDYMANAGED"].Length > 0)
        {
            return null; // our own Caddy may be using the ports
        }

        var program = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Caddy", "caddy.exe");
        if (File.Exists(program))
        {
            return $"There already is a '{program}' that EntitleForge didn't install. Move it away, or continue without Caddy.";
        }

        var used = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(e => e.Port).ToList();
        foreach (var port in new[] { 80, 443 })
        {
            if (used.Contains(port))
            {
                return $"Another program on this computer, such as IIS, already uses port {port}. Caddy needs ports 80 and 443. Stop that program, or continue without Caddy.";
            }
        }

        return null;
    }

    private static string? FindFileProblem(string path, string pemLabel, string what)
    {
        if (path.Length == 0)
        {
            return $"Choose the {what}.";
        }

        try
        {
            var file = new FileInfo(path);
            if (!Path.IsPathRooted(path) || !file.Exists)
            {
                return $"The {what} '{path}' doesn't exist.";
            }

            // The key's label can say more, such as "RSA PRIVATE KEY".
            var text = file.Length < 1_000_000 ? File.ReadAllText(path) : "";
            if (text.Contains("ENCRYPTED"))
            {
                return $"The {what} '{path}' has a password. Caddy needs a file without one.";
            }

            return text.Contains("-----BEGIN ") && text.Contains(pemLabel + "-----")
                ? null
                : $"The {what} '{path}' isn't a PEM file. Convert a .pfx file first, as the server guide describes.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return $"The {what} '{path}' can't be opened. {ex.Message}";
        }
    }

    private static ActionResult Browse(Session session, string property, string title, string filter)
    {
        var owner = new Window(GetForegroundWindow());
        string? chosen = null;
        // Windows' file dialog needs a thread of its own kind.
        var thread = new Thread(() =>
        {
            using var dialog = new OpenFileDialog { Title = title, Filter = filter, RestoreDirectory = true };
            if (dialog.ShowDialog(owner) == DialogResult.OK)
            {
                chosen = dialog.FileName;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (chosen is not null)
        {
            session[property] = chosen;
        }

        return ActionResult.Success;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private sealed class Window(IntPtr handle) : IWin32Window
    {
        public IntPtr Handle { get; } = handle;
    }
}
