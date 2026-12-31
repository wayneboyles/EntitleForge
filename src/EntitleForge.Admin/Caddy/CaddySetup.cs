using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.ServiceProcess;

using EntitleForge.Admin.Utils;

using Microsoft.Win32;

namespace EntitleForge.Admin.Caddy;

/// <summary>
/// <c>EntitleForge.Admin --setup-caddy=…</c>: sets up, updates and removes Caddy, the web server that makes EntitleForge
/// reachable over HTTPS. The Windows installer runs it, as SYSTEM.
/// </summary>
/// <remarks>
/// <para>The installer brings caddy.exe along but doesn't own the installed copy. Windows Installer removes everything it owns,
/// and Caddy may have to stay, because it can also serve other sites.</para>
/// <para>A Caddy that setup didn't install is never touched. The registry says which one it did.</para>
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class CaddySetup
{
    /// <summary>
    /// The command line option. Its value is install, update, undo, finish, detach or remove.
    /// </summary>
    public const string Option = "setup-caddy";

    // All permanent once released: later versions find an installed Caddy by them. The installer reads them too.
    private const string ServiceName = "caddy";
    private const string RegistryPath = @"SOFTWARE\EntitleForge\Caddy";
    private const string AddressValue = "Address";
    private const string ManagedValue = "Managed";
    private const string UndoValue = "Undo";
    private const string UndoAddressValue = "UndoAddress";
    private const string OwnsDataValue = "OwnsData";
    private const string FirewallRule = "Caddy (EntitleForge)";

    private const string PreviousSuffix = ".previous";

    // NT SERVICE\caddy. Windows derives it from the service's name: "sc.exe showsid caddy".
    private static readonly SecurityIdentifier Account = new("S-1-5-80-2190508307-2256146563-3368968450-2768025706-362146610");

    private readonly IConfiguration _configuration;
    private readonly string _package = Path.Combine(AppContext.BaseDirectory, "caddy");
    private readonly string _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Caddy");
    private readonly string _data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Caddy");
    private readonly string _settings = Path.Combine(AppContext.BaseDirectory, CaddySite.SettingsFile);

    private CaddySetup(IConfiguration configuration) => _configuration = configuration;

    private string Program => Path.Combine(_folder, "caddy.exe");

    private string Caddyfile => Path.Combine(_folder, "Caddyfile");

    private string Site => Path.Combine(_folder, "sites", "entitleforge.caddy");

    private string Certificate => Path.Combine(_data, "certificates", "entitleforge.crt");

    private string Key => Path.Combine(_data, "certificates", "entitleforge.key");

    // What setup can change. Undo puts all of it back.
    private string[] Files => [Program, Caddyfile, Site, Certificate, Key, _settings];

    /// <summary>
    /// Runs one command.
    /// </summary>
    /// <param name="configuration">The app's configuration, with the command line.</param>
    /// <returns>The process exit code: 0 on success, 1 on failure.</returns>
    public static int Run(IConfiguration configuration)
    {
        var action = configuration[Option];
        var setup = new CaddySetup(configuration);
        try
        {
            switch (action)
            {
                case "install": setup.Install(); break;
                case "update": setup.Update(); break;
                case "undo": setup.Undo(); break;
                case "finish": setup.Finish(); break;
                case "detach": setup.Remove(keepCaddy: true); break;
                case "remove": setup.Remove(keepCaddy: false); break;
                default: throw new InvalidOperationException($"--{Option} doesn't know '{action}'.");
            }

            return 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Everything else too: the installer can only show that it failed, so the reason must reach the event log.
            var what = action is "install" or "update" ? "Caddy was not set up." : $"Setup step '{action}' for Caddy failed.";
            InstallerLog.Error($"{what} {ex.Message}");
            return 1;
        }
    }

    private void Install()
    {
        var name = _configuration["caddy-name"]?.Trim().ToLowerInvariant();
        string? certificate = PathOption("caddy-certificate"), key = PathOption("caddy-key");
        var ownCertificate = _configuration["caddy-own-certificate"] == "1";
        if (PublicName.FindProblem(name, ownCertificate) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        if (ownCertificate)
        {
            CheckCertificate(name!, certificate, key);
        }

        var address = ReadMarker(AddressValue);
        var exists = ServiceExists();
        if (address == name && exists && !ownCertificate)
        {
            // Somebody ran the same silent install again. The site may have been changed since, so leave it.
            Update();
            return;
        }

        if (address is null && (exists || File.Exists(Program)))
        {
            throw new InvalidOperationException("Caddy is already on this computer, and EntitleForge didn't install it. Add EntitleForge to its Caddyfile yourself, as the server guide describes.");
        }

        BeginUndo(address);
        StopService();
        CheckPorts();

        var ports = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(e => e.Port).ToHashSet();
        var site = CaddySite.Create(name!, _configuration["caddy-staff"] == "1", _configuration, ports);

        // The keys of the certificates are in here, so only SYSTEM, Administrators and Caddy may open it.
        var ownsData = !Directory.Exists(_data);
        WindowsDataFolder.Prepare(_data, Account);
        if (ownsData)
        {
            WriteMarker(OwnsDataValue, "1");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Certificate)!);
        Directory.CreateDirectory(Path.GetDirectoryName(Site)!);
        CopyProgram();
        if (ownCertificate)
        {
            // Copies, because Caddy's account can't open the originals.
            File.WriteAllBytes(Certificate, File.ReadAllBytes(certificate!));
            File.WriteAllBytes(Key, File.ReadAllBytes(key!));
        }

        if (!File.Exists(Caddyfile))
        {
            File.WriteAllText(Caddyfile, CaddySite.MainCaddyfile(_data));
        }
        else if (!File.ReadLines(Caddyfile).Any(l => l.Trim() == CaddySite.Import))
        {
            throw new InvalidOperationException($"Add the line '{CaddySite.Import}' to '{Caddyfile}' and install again. EntitleForge doesn't change this file.");
        }

        File.WriteAllText(Site, ownCertificate ? site.ToCaddyfile(Certificate, Key) : site.ToCaddyfile(null, null));
        File.WriteAllText(_settings, site.Settings);
        Tool(Program, ["validate", "--config", Caddyfile, "--adapter", "caddyfile"]);

        WriteMarker(AddressValue, name!);
        WriteMarker(ManagedValue, "1"); // for the installer, which can't tell an empty address from none
        if (!exists)
        {
            CreateService();
        }

        OpenFirewall();
        StartService(checkPort: true);
    }

    private void Update()
    {
        if (ReadMarker(AddressValue) is not { } address || !ServiceExists())
        {
            return;
        }

        if (!IsNewer(Path.Combine(_package, "caddy.exe"), Program))
        {
            return;
        }

        BeginUndo(address);
        StopService();
        CopyProgram();
        // Without the port check: the administrator may have changed the sites.
        StartService(checkPort: false);
    }

    // Notes how things were, so that a later failure of the installer can put them back.
    private void BeginUndo(string? address)
    {
        Finish();
        foreach (var file in Files.Where(File.Exists))
        {
            File.Copy(file, file + PreviousSuffix, overwrite: true);
        }

        WriteMarker(UndoAddressValue, address ?? "");
        WriteMarker(UndoValue, address is null ? "new" : "existing");
    }

    private void Undo()
    {
        if (ReadMarker(UndoValue) is not { } undo)
        {
            return;
        }

        StopService();
        foreach (var file in Files)
        {
            if (File.Exists(file + PreviousSuffix))
            {
                File.Move(file + PreviousSuffix, file, overwrite: true);
            }
            else
            {
                DeleteFile(file);
            }
        }

        if (undo == "new")
        {
            RemoveCaddy();
            return;
        }

        WriteMarker(AddressValue, ReadMarker(UndoAddressValue) ?? "");
        Finish();
        StartService(checkPort: false);
    }

    private void Finish()
    {
        foreach (var file in Files)
        {
            DeleteFile(file + PreviousSuffix);
        }

        using var marker = Registry.LocalMachine.OpenSubKey(RegistryPath, writable: true);
        marker?.DeleteValue(UndoValue, throwOnMissingValue: false);
        marker?.DeleteValue(UndoAddressValue, throwOnMissingValue: false);
    }

    private void Remove(bool keepCaddy)
    {
        if (ReadMarker(AddressValue) is null)
        {
            return;
        }

        foreach (var file in new[] { _settings, Site, Certificate, Key })
        {
            DeleteFile(file);
        }

        StopService();
        if (keepCaddy)
        {
            // Still marked as ours, so that installing EntitleForge again can use it.
            WriteMarker(AddressValue, "");
            StartService(checkPort: false);
            return;
        }

        if (File.Exists(Caddyfile) && File.ReadAllText(Caddyfile) == CaddySite.MainCaddyfile(_data))
        {
            File.Delete(Caddyfile);
        }

        DeleteFile(Program);
        RemoveCaddy();
    }

    // Everything but the files in Files. What an administrator added is kept: other sites, a changed Caddyfile, and then
    // also the certificates.
    private void RemoveCaddy()
    {
        if (ServiceExists())
        {
            Tool("sc.exe", ["delete", ServiceName]);
        }

        Tool("netsh.exe", ["advfirewall", "firewall", "delete", "rule", $"name={FirewallRule}"], mayFail: true);

        DeleteFile(Path.Combine(_folder, "LICENSE"));
        DeleteIfEmpty(Path.GetDirectoryName(Site)!);
        DeleteIfEmpty(_folder);
        if (!Directory.Exists(_folder) && Directory.Exists(_data) && ReadMarker(OwnsDataValue) == "1")
        {
            Directory.Delete(_data, recursive: true);
        }

        Registry.LocalMachine.DeleteSubKeyTree(RegistryPath, throwOnMissingSubKey: false);
    }

    // File.Delete accepts a missing file, but not a missing folder.
    private static void DeleteFile(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    private static void DeleteIfEmpty(string folder)
    {
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }

    private static void CheckCertificate(string name, string? certificate, string? key)
    {
        if (certificate is null || key is null)
        {
            throw new InvalidOperationException("Choose both the certificate and its key, or let Caddy get a certificate from Let's Encrypt.");
        }

        X509Certificate2 loaded;
        try
        {
            loaded = X509Certificate2.CreateFromPemFile(certificate, key);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            throw new InvalidOperationException($"'{certificate}' and '{key}' aren't a certificate and its key, as PEM files without a password. {ex.Message}", ex);
        }

        using (loaded)
        {
            if (!loaded.MatchesHostname(name))
            {
                throw new InvalidOperationException($"The certificate '{certificate}' isn't for {name}.");
            }

            if (loaded.NotAfter < DateTime.Now)
            {
                throw new InvalidOperationException($"The certificate '{certificate}' expired on {loaded.NotAfter:yyyy-MM-dd}.");
            }
        }
    }

    private static void CheckPorts()
    {
        foreach (var port in new[] { 80, 443 })
        {
            if (IsListening(port))
            {
                throw new InvalidOperationException($"Another program, such as IIS, already uses port {port}. Caddy needs ports 80 and 443. Stop that program and install again.");
            }
        }
    }

    private static bool IsListening(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == port);

    private void CopyProgram()
    {
        var packaged = Path.Combine(_package, "caddy.exe");
        if (IsNewer(packaged, Program))
        {
            File.Copy(packaged, Program, overwrite: true);
        }

        File.Copy(Path.Combine(_package, "LICENSE"), Path.Combine(_folder, "LICENSE"), overwrite: true);
    }

    // The administrator may have installed a later Caddy than the one that came with EntitleForge.
    private static bool IsNewer(string packaged, string installed) =>
        !File.Exists(installed) || VersionOf(packaged) > VersionOf(installed);

    private static Version VersionOf(string file)
    {
        var info = FileVersionInfo.GetVersionInfo(file);
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
    }

    private static bool ServiceExists()
    {
        var services = ServiceController.GetServices();
        var exists = services.Any(s => s.ServiceName.Equals(ServiceName, StringComparison.OrdinalIgnoreCase));
        Array.ForEach(services, s => s.Dispose());
        return exists;
    }

    private void CreateService()
    {
        // Its own account rather than SYSTEM: this is the program that everyone on the internet can talk to.
        Tool("sc.exe", ["create", ServiceName, "binPath=", $"\"{Program}\" run --config \"{Caddyfile}\" --adapter caddyfile", "start=", "auto",
            "obj=", $@"NT SERVICE\{ServiceName}", "DisplayName=", "Caddy"]);
        Tool("sc.exe", ["description", ServiceName, "Web server. Passes HTTPS visitors on to EntitleForge."]);
        Tool("sc.exe", ["failure", ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/5000/restart/5000"]);
    }

    private void OpenFirewall()
    {
        // Not a reason to stop: the computer may use another firewall.
        Tool("netsh.exe", ["advfirewall", "firewall", "delete", "rule", $"name={FirewallRule}"], mayFail: true);
        Tool("netsh.exe", ["advfirewall", "firewall", "add", "rule", $"name={FirewallRule}", "dir=in", "action=allow", $"program={Program}",
            "protocol=TCP", "localport=80,443"], mayFail: true);
        Tool("netsh.exe", ["advfirewall", "firewall", "add", "rule", $"name={FirewallRule}", "dir=in", "action=allow", $"program={Program}",
            "protocol=UDP", "localport=443"], mayFail: true);
    }

    private void StopService()
    {
        if (!ServiceExists())
        {
            return;
        }

        using var service = new ServiceController(ServiceName);
        if (service.Status != ServiceControllerStatus.Stopped)
        {
            if (service.Status != ServiceControllerStatus.StopPending)
            {
                service.Stop();
            }

            service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
        }

        WaitForProgram();
    }

    // Windows reports "stopped" before the process has ended, and caddy.exe can't be replaced or deleted until then.
    private void WaitForProgram()
    {
        for (var wait = Stopwatch.StartNew(); File.Exists(Program); Thread.Sleep(200))
        {
            try
            {
                using var file = File.Open(Program, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (wait.Elapsed > TimeSpan.FromSeconds(30))
                {
                    throw new InvalidOperationException($"Another program still uses '{Program}'. {ex.Message}", ex);
                }
            }
        }
    }

    private static void StartService(bool checkPort)
    {
        using var service = new ServiceController(ServiceName);
        service.Start();
        service.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));

        // Caddy reports "running" before it opens its ports, and ends when it can't.
        for (var wait = Stopwatch.StartNew(); checkPort && !IsListening(443); Thread.Sleep(200))
        {
            service.Refresh();
            if (service.Status == ServiceControllerStatus.Stopped || wait.Elapsed > TimeSpan.FromSeconds(30))
            {
                throw new InvalidOperationException("Caddy started, but doesn't listen on port 443.");
            }
        }
    }

    private string? PathOption(string option) =>
        _configuration[option]?.Trim() is { Length: > 0 } path ? Path.GetFullPath(path) : null;

    // Null when this Caddy isn't ours. Empty when it is, but EntitleForge was removed from it.
    private static string? ReadMarker(string value)
    {
        using var marker = Registry.LocalMachine.OpenSubKey(RegistryPath);
        return marker?.GetValue(value) as string;
    }

    private static void WriteMarker(string value, string data)
    {
        using var marker = Registry.LocalMachine.CreateSubKey(RegistryPath);
        marker.SetValue(value, data);
    }

    private static void Tool(string file, IEnumerable<string> arguments, bool mayFail = false)
    {
        var name = Path.GetFileName(file);
        // By full path, so that no other folder's program of the same name runs as SYSTEM.
        var path = Path.IsPathFullyQualified(file) ? file : Path.Combine(Environment.SystemDirectory, file);
        using var process = Process.Start(new ProcessStartInfo(path, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 && !mayFail)
        {
            var reason = $"{output}{Environment.NewLine}{error.Result}".Trim();
            throw new InvalidOperationException($"{name} stopped with code {process.ExitCode}: {reason[Math.Max(0, reason.Length - 1000)..]}");
        }
    }
}
