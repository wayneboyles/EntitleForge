using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using EntitleForge.Machines;
using EntitleForge.Validation;

namespace EntitleForge.Keys;

/// <summary>
/// Turns <see cref="LicenseData"/> into a signed key string and back.
/// </summary>
/// <remarks>
/// Binary layout (format version 2 or 3, little-endian):
/// <code>
///  0     1  format version (2, or 3 when the license has flags)
///  1     1  signing key id (per product)
///  2     2  product id (uint16)
///  4    16  license id (Guid)
/// 20     1  edition code
/// 21     8  feature mask
/// 29     4  issued   (unix seconds, uint32)
/// 33     4  expires  (unix seconds, uint32; 0 = never)
/// 37     1  flags (<see cref="LicenseFlags"/>; version 3 only, otherwise absent)
///  +     1  machine id length (0 or 10), followed by the machine id bytes
///  n     1  customer name length (0..64), followed by the UTF-8 bytes
///  end  64  ECDSA P-256 / SHA-256 signature (IEEE P1363 r||s) over all bytes before it
/// </code>
/// The whole thing is Base32-encoded in groups of 5 characters.
/// Byte 0 selects the layout, so later versions can be added alongside this one. Keys without flags are still written as
/// version 2, byte for byte as before, so app builds that only know version 2 keep accepting them. Only keys with flags need
/// EntitleForge with version 3 support.
/// (Version 1 had no product id. It was only used by the single-product prototype and is no longer accepted.)
/// </remarks>
public static class LicenseKeyCodec
{
    /// <summary>
    /// The format version of keys without flags.
    /// </summary>
    public const byte FormatVersion = 2;

    /// <summary>
    /// The format version of keys that carry <see cref="LicenseFlags"/>.
    /// </summary>
    public const byte FormatVersionWithFlags = 3;

    /// <summary>
    /// Length in bytes of the ECDSA P-256 signature at the end of a key.
    /// </summary>
    public const int SignatureLength = 64;

    /// <summary>
    /// The most bytes of UTF-8 customer name a key holds. Longer names are truncated.
    /// </summary>
    public const int MaxCustomerNameBytes = 64;

    /// <summary>
    /// Longest key text accepted, so pasted garbage is rejected before decoding. Real keys are under 250 characters.
    /// </summary>
    public const int MaxKeyTextLength = 1024;

    private const int FixedHeaderLength = 37;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Serializes and signs a license, returning the key text to give the customer.
    /// </summary>
    /// <param name="license">The license to encode.</param>
    /// <param name="signingKey">The product's ECDSA P-256 private key with the id in <see cref="LicenseData.KeyId"/>.</param>
    /// <returns>The key, Base32-encoded in groups of 5 characters.</returns>
    /// <exception cref="InvalidOperationException">The signing key is not ECDSA P-256.</exception>
    public static string Encode(LicenseData license, ECDsa signingKey)
    {
        var payload = SerializePayload(license);
        var signature = signingKey.SignData(payload, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        if (signature.Length != SignatureLength)
        {
            throw new InvalidOperationException("Signing key must be ECDSA P-256.");
        }

        return Base32.Encode([.. payload, .. signature], groupSize: 5);
    }

    /// <summary>
    /// Parses a key without checking the signature. Use <see cref="LicenseValidator"/> to trust it.
    /// </summary>
    /// <remarks>Never throws: any input that is not a well-formed key returns false.</remarks>
    /// <param name="key">The key text, in any case and with any spacing or separators.</param>
    /// <param name="decoded">The key's parts, or null when it is not a well-formed key.</param>
    /// <returns>True when the key is well formed.</returns>
    public static bool TryDecode(string? key, out DecodedKey? decoded)
    {
        decoded = null;
        if (key is null || key.Length > MaxKeyTextLength || !Base32.TryDecode(key, out var bytes))
        {
            return false;
        }

        if (bytes.Length < FixedHeaderLength + 2 + SignatureLength)
        {
            return false;
        }

        var payload = new ReadOnlySpan<byte>(bytes, 0, bytes.Length - SignatureLength);
        var signature = bytes.AsSpan(bytes.Length - SignatureLength);
        if (payload[0] is not (FormatVersion or FormatVersionWithFlags))
        {
            return false;
        }

        bool hasFlags = payload[0] == FormatVersionWithFlags;
        // Fixed header, flags byte (v3), machine id length byte and customer name length byte.
        if (payload.Length < FixedHeaderLength + (hasFlags ? 1 : 0) + 2)
        {
            return false;
        }

        int pos = 1;
        byte keyId = payload[pos++];
        ushort productId = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(pos, 2)); pos += 2;
        var licenseId = new Guid(payload.Slice(pos, 16)); pos += 16;
        byte edition = payload[pos++];
        ulong features = BinaryPrimitives.ReadUInt64LittleEndian(payload.Slice(pos, 8)); pos += 8;
        uint issued = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(pos, 4)); pos += 4;
        uint expires = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(pos, 4)); pos += 4;
        var flags = hasFlags ? (LicenseFlags)payload[pos++] : LicenseFlags.None;
        if (hasFlags && (flags == LicenseFlags.None || (flags & ~LicenseFlags.OfflineOnly) != 0))
        {
            return false; // unknown flags
        }

        int machineLen = payload[pos++];
        if (machineLen is not (0 or MachineId.Length) || pos + machineLen + 1 > payload.Length)
        {
            return false;
        }

        MachineId? machine = machineLen == 0 ? null : MachineId.FromBytes(payload.Slice(pos, machineLen));
        pos += machineLen;

        int nameLen = payload[pos++];
        if (nameLen > MaxCustomerNameBytes || pos + nameLen != payload.Length)
        {
            return false;
        }

        string name;
        try { name = StrictUtf8.GetString(payload.Slice(pos, nameLen)); }
        catch (DecoderFallbackException) { return false; }

        var license = new LicenseData
        {
            ProductId = productId,
            KeyId = keyId,
            LicenseId = licenseId,
            Edition = edition,
            Features = features,
            IssuedUtc = DateTimeOffset.FromUnixTimeSeconds(issued),
            ExpiresUtc = expires == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(expires),
            MachineId = machine,
            CustomerName = name,
            Flags = flags,
        };
        decoded = new DecodedKey(license, payload.ToArray(), signature.ToArray());
        return true;
    }

    /// <summary>
    /// Normalizes user input (case, spacing, separators) to the canonical key text.
    /// </summary>
    /// <param name="key">The key text as the user entered it.</param>
    /// <returns>The canonical key text, or the trimmed input when it is not Base32.</returns>
    public static string Normalize(string key) =>
        Base32.TryDecode(key, out var bytes) ? Base32.Encode(bytes, groupSize: 5) : key.Trim();

    private static byte[] SerializePayload(LicenseData license)
    {
        var name = TruncateUtf8(license.CustomerName ?? "", MaxCustomerNameBytes);
        int machineLen = license.MachineId is null ? 0 : MachineId.Length;
        bool hasFlags = license.Flags != LicenseFlags.None;
        var buffer = new byte[FixedHeaderLength + (hasFlags ? 1 : 0) + 1 + machineLen + 1 + name.Length];
        var span = buffer.AsSpan();

        int pos = 0;
        span[pos++] = hasFlags ? FormatVersionWithFlags : FormatVersion;
        span[pos++] = license.KeyId;
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(pos, 2), license.ProductId); pos += 2;
        license.LicenseId.TryWriteBytes(span.Slice(pos, 16)); pos += 16;
        span[pos++] = license.Edition;
        BinaryPrimitives.WriteUInt64LittleEndian(span.Slice(pos, 8), license.Features); pos += 8;
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(pos, 4), ToUnix(license.IssuedUtc)); pos += 4;
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(pos, 4), license.ExpiresUtc is { } e ? ToUnix(e) : 0); pos += 4;
        if (hasFlags)
        {
            span[pos++] = (byte)license.Flags;
        }

        span[pos++] = (byte)machineLen;
        if (license.MachineId is { } m) { m.Bytes.CopyTo(span.Slice(pos)); pos += machineLen; }

        span[pos++] = (byte)name.Length;
        name.CopyTo(span.Slice(pos));
        return buffer;
    }

    private static uint ToUnix(DateTimeOffset value) => checked((uint)value.ToUnixTimeSeconds());

    private static byte[] TruncateUtf8(string value, int maxBytes)
    {
        var bytes = Encoding.UTF8.GetBytes(value.Trim());
        if (bytes.Length <= maxBytes)
        {
            return bytes;
        }
        // Cut back to a character boundary so the result is still valid UTF-8.
        int len = maxBytes;
        while (len > 0 && (bytes[len] & 0xC0) == 0x80)
        {
            len--;
        }

        return bytes[..len];
    }
}
