using System;
using System.Linq;
using System.Net;

namespace EntitleForge.Admin.Caddy;

/// <summary>
/// Checks the public name typed into the Windows installer. The installer's own page compiles this file too, for .NET
/// Framework, so it only uses what both have.
/// </summary>
public static class PublicName
{
    // Names that only exist inside a network. Let's Encrypt gives no certificates for them.
    private static readonly string[] PrivateEndings = [".local", ".localhost", ".internal", ".lan", ".home", ".corp", ".test", ".arpa", ".invalid"];

    /// <summary>
    /// Finds out what is wrong with a name. Only letters, digits, hyphens and dots get through, so it is safe in a Caddyfile.
    /// </summary>
    /// <param name="name">The name, such as licensing.example.com.</param>
    /// <param name="ownCertificate">False when Let's Encrypt has to be able to give a certificate for it.</param>
    /// <returns>What to correct, or null when the name can be used.</returns>
    public static string? FindProblem(string? name, bool ownCertificate)
    {
        if (name is null || name.Length == 0)
        {
            return "Enter the public name of this server, such as licensing.example.com.";
        }

        if (name.Contains("/") || name.Contains(":"))
        {
            return "Enter only the name, such as licensing.example.com, without https:// or a port.";
        }

        if (IPAddress.TryParse(name, out _))
        {
            return "Enter a name, such as licensing.example.com. An IP address can't be used.";
        }

        var parts = name.Split('.');
        if (name.Length > 253 || !parts.All(IsLabel))
        {
            return $"'{name}' isn't a valid name. Use letters, digits, hyphens and dots, such as licensing.example.com.";
        }

        if (!ownCertificate && (parts.Length < 2 || PrivateEndings.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase))))
        {
            return $"Let's Encrypt can't give a certificate for '{name}', because it isn't a public name. Use another name, or your own certificate.";
        }

        return null;
    }

    private static bool IsLabel(string label) =>
        label.Length is > 0 and <= 63 && label[0] != '-' && label[label.Length - 1] != '-'
        && label.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-');
}
