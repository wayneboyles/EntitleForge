using System.Globalization;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Shows file sizes.
/// </summary>
internal static class ByteSize
{
    private static readonly string[] Units = ["bytes", "KB", "MB", "GB", "TB"];

    /// <summary>
    /// Formats a size with a fitting unit, such as "1.5 MB". One KB is 1024 bytes.
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The text.</returns>
    public static string Format(long bytes)
    {
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < Units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return size.ToString("0.#", CultureInfo.CurrentCulture) + " " + Units[unit];
    }
}
