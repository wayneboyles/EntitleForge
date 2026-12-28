using System.Text;

using Net.Codecrete.QrCodeGenerator;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Shows authenticator keys, and tidies the codes people type.
/// </summary>
public static class TwoFactorCodes
{
    private const string Issuer = "EntitleForge";
    private const int QuietZone = 4; // the white edge that scanners need, in modules

    /// <summary>
    /// Draws the QR code that adds an account to an authenticator app.
    /// </summary>
    /// <param name="userName">The user name, which the app shows.</param>
    /// <param name="key">The authenticator key.</param>
    /// <returns>An SVG path, and the width and height of its view box.</returns>
    public static (string Path, int Size) CreateQrCode(string userName, string key)
    {
        var code = QrCode.EncodeText(CreateUri(userName, key), QrCode.Ecc.Medium);
        return (code.ToGraphicsPath(QuietZone), code.Size + (2 * QuietZone));
    }

    /// <summary>
    /// Makes the address inside the QR code.
    /// </summary>
    /// <param name="userName">The user name, which the app shows.</param>
    /// <param name="key">The authenticator key.</param>
    /// <returns>The "otpauth" address.</returns>
    public static string CreateUri(string userName, string key) =>
        $"otpauth://totp/{Issuer}:{Uri.EscapeDataString(userName)}?secret={key}&issuer={Issuer}&digits=6";

    /// <summary>
    /// Splits a key in groups of four, for typing it.
    /// </summary>
    /// <param name="key">The authenticator key.</param>
    /// <returns>The key with spaces.</returns>
    public static string Group(string key) => string.Join(' ', key.Chunk(4).Select(c => new string(c)));

    /// <summary>
    /// Removes the spaces and dashes from a typed app code.
    /// </summary>
    /// <param name="typed">The code as typed.</param>
    /// <returns>The code as the app made it.</returns>
    public static string CleanCode(string typed) => Letters(typed);

    /// <summary>
    /// Puts a typed recovery code in the form it was given out: capitals, with a dash in the middle.
    /// </summary>
    /// <param name="typed">The code as typed.</param>
    /// <returns>The code as it was given out.</returns>
    public static string CleanRecoveryCode(string typed)
    {
        var code = Letters(typed).ToUpperInvariant();
        return code.Length == 10 ? $"{code[..5]}-{code[5..]}" : code;
    }

    private static string Letters(string typed) => typed.Where(char.IsLetterOrDigit).Aggregate(new StringBuilder(), (s, c) => s.Append(c)).ToString();
}
