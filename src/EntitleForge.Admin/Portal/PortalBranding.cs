using System.Globalization;
using System.Text.RegularExpressions;

using EntitleForge.Admin.Settings;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// How the customer portal looks, which Administrators change on the settings page: the logo and color of the seller.
/// </summary>
public sealed partial record PortalBranding : ISettingsSection
{
    /// <summary>
    /// The largest logo, in bytes. It is read from the database with every portal page.
    /// </summary>
    public const int MaxLogoBytes = 100 * 1024;

    // Readable on white, by the WCAG AA level for text.
    private const double MinContrast = 4.5;

    private static readonly (int R, int G, int B) White = (255, 255, 255);
    private static readonly (int R, int G, int B) Ink = (0x18, 0x24, 0x33);

    /// <inheritdoc />
    public static string SectionName => "PortalBranding";

    /// <summary>
    /// The color of buttons and links, such as "#0F766E", or null for the default.
    /// </summary>
    public string? AccentColor { get; set; }

    /// <summary>
    /// The logo file in Base64, or null for the default icon.
    /// </summary>
    public string? Logo { get; set; }

    /// <summary>
    /// Leaves the logo out of the text a record makes of all its values.
    /// </summary>
    /// <returns>The section's name.</returns>
    public override string ToString() => SectionName;

    /// <summary>
    /// Makes the CSS variables for the accent color. Text on the color is white or dark, whichever is easier to read, and
    /// text in the color is darkened until it can be read on white.
    /// </summary>
    /// <returns>The value of a style attribute, or null for the default color.</returns>
    public string? ToStyle()
    {
        if (Parse(AccentColor) is not { } accent)
        {
            return null; // also for a value that isn't a color, which must never reach the page
        }

        var onAccent = Contrast(accent, White) >= Contrast(accent, Ink) ? White : Ink;
        var text = accent;
        while (Contrast(text, White) < MinContrast)
        {
            text = (text.R * 95 / 100, text.G * 95 / 100, text.B * 95 / 100);
        }

        return $"--tblr-primary:{Hex(accent)};--tblr-primary-rgb:{accent.R},{accent.G},{accent.B};--tblr-primary-fg:{Hex(onAccent)};"
            + $"--accent-text:{Hex(text)};--tblr-link-color-rgb:{text.R},{text.G},{text.B};--tblr-link-hover-color-rgb:{text.R},{text.G},{text.B}";
    }

    /// <summary>
    /// The colors for an email's button.
    /// </summary>
    /// <returns>The background and the text color, as hexadecimal colors.</returns>
    public (string Background, string Text) ButtonColors() => Parse(AccentColor) is { } accent
        ? (Hex(accent), Hex(Contrast(accent, White) >= Contrast(accent, Ink) ? White : Ink))
        : ("#066fd1", "#ffffff");

    /// <summary>
    /// Checks the values.
    /// </summary>
    /// <exception cref="ArgumentException">A value is wrong. The message is for the user.</exception>
    public void Validate()
    {
        if (AccentColor is not null && Parse(AccentColor) is null)
        {
            throw new ArgumentException("Enter the color as # and six digits, such as #0F766E.");
        }

        if (Logo is null)
        {
            return;
        }

        var bytes = DecodeLogo();
        if (bytes is { Length: > MaxLogoBytes })
        {
            throw new ArgumentException($"The logo can't be larger than {MaxLogoBytes / 1024} KB.");
        }

        if (bytes is null || ImageType(bytes) is null)
        {
            throw new ArgumentException("The logo must be a PNG, JPEG or WebP image.");
        }
    }

    /// <summary>
    /// Reads the logo.
    /// </summary>
    /// <returns>The file, or null if there is none.</returns>
    public byte[]? DecodeLogo()
    {
        try { return string.IsNullOrEmpty(Logo) ? null : Convert.FromBase64String(Logo); }
        catch (FormatException) { return null; }
    }

    /// <summary>
    /// Recognizes an image by its first bytes, not by what the browser says it is. SVG is left out on purpose: it can contain
    /// scripts, and they would run on the address of the staff app.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>The media type, or null if it isn't an image the portal accepts.</returns>
    public static string? ImageType(ReadOnlySpan<byte> file) =>
        file.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : file.Length > 12 && file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBP"u8) ? "image/webp"
        : null;

    private static (int R, int G, int B)? Parse(string? color) => color is not null && HexColor().IsMatch(color)
        ? (Part(color, 1), Part(color, 3), Part(color, 5))
        : null;

    private static int Part(string color, int start) => int.Parse(color.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string Hex((int R, int G, int B) c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    // WCAG 2 contrast ratio.
    private static double Contrast((int R, int G, int B) a, (int R, int G, int B) b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance((int R, int G, int B) c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    private static double Linear(int channel)
    {
        var c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColor();
}
