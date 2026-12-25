using System.Text;

namespace EntitleForge.Keys;

/// <summary>
/// RFC 4648 Base32 without padding. Decoding ignores case, whitespace and dashes, and accepts the
/// common look-alikes 0/1/8 (as O/I/B), so keys survive copying through email or retyping.
/// </summary>
public static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>
    /// Encodes bytes as Base32 text, optionally split into groups of characters.
    /// </summary>
    /// <param name="data">The bytes to encode.</param>
    /// <param name="groupSize">Characters per group, or 0 for one unbroken string.</param>
    /// <param name="separator">The character written between groups.</param>
    /// <returns>The encoded text.</returns>
    public static string Encode(ReadOnlySpan<byte> data, int groupSize = 0, char separator = '-')
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5 + data.Length / 2);
        int buffer = 0, bits = 0, written = 0;

        void Append(char c)
        {
            if (groupSize > 0 && written > 0 && written % groupSize == 0)
            {
                sb.Append(separator);
            }

            sb.Append(c);
            written++;
        }

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0)
        {
            Append(Alphabet[(buffer << (5 - bits)) & 31]);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Decodes Base32 text, ignoring case, whitespace, dashes and padding, and accepting the look-alikes 0, 1 and 8.
    /// </summary>
    /// <param name="text">The text to decode.</param>
    /// <param name="result">The decoded bytes, or an empty array when the text is not valid Base32.</param>
    /// <returns>True when the text decoded to at least one byte.</returns>
    public static bool TryDecode(string? text, out byte[] result)
    {
        result = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var output = new List<byte>(text.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (var raw in text)
        {
            if (raw is '-' or ' ' or '\t' or '\r' or '\n' or '=')
            {
                continue;
            }

            int value = Map(char.ToUpperInvariant(raw));
            if (value < 0)
            {
                return false;
            }

            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                output.Add((byte)(buffer >> (bits - 8)));
                bits -= 8;
                buffer &= (1 << bits) - 1;
            }
        }
        result = [.. output];
        return result.Length > 0;
    }

    private static int Map(char c) => c switch
    {
        >= 'A' and <= 'Z' => c - 'A',
        >= '2' and <= '7' => c - '2' + 26,
        '0' => 'O' - 'A',
        '1' => 'I' - 'A',
        '8' => 'B' - 'A',
        _ => -1,
    };
}
