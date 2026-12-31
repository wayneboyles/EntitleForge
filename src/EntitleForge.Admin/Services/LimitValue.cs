using System.Globalization;

using EntitleForge.Products;

namespace EntitleForge.Admin.Services;

/// <summary>
/// Reads and writes limit values as staff see them: a whole number, or "unlimited".
/// </summary>
public static class LimitValue
{
    private const string UnlimitedText = "unlimited";

    /// <summary>
    /// Formats a value so that <see cref="Parse"/> reads it back.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The digits, or "unlimited".</returns>
    public static string Format(long value) =>
        value == LicensedLimit.Unlimited ? UnlimitedText : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads a value.
    /// </summary>
    /// <param name="text">What the user entered.</param>
    /// <returns>The value, or null when nothing was entered.</returns>
    /// <exception cref="ArgumentException">It is not a whole number of 0 or more, nor "unlimited".</exception>
    public static long? Parse(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.Equals(UnlimitedText, StringComparison.OrdinalIgnoreCase))
        {
            return LicensedLimit.Unlimited;
        }

        // Digits only: "1,000" and "1.000" mean different numbers in different countries.
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"'{text}' is not a valid limit. Enter a whole number without separators, or \"{UnlimitedText}\".");
    }
}
