using System.Security.Cryptography;
using System.Text;
using EntitleForge.Keys;

namespace EntitleForge.Machines;

/// <summary>
/// A short, stable, privacy-preserving machine fingerprint (10 bytes, shown as XXXX-XXXX-XXXX-XXXX).
/// It is a salted hash of the OS installation id, so it reveals nothing about the machine.
/// </summary>
public sealed class MachineId : IEquatable<MachineId>
{
    /// <summary>
    /// The length of a machine id in bytes.
    /// </summary>
    public const int Length = 10;

    private readonly byte[] _bytes;

    private MachineId(byte[] bytes) => _bytes = bytes;

    /// <summary>
    /// The id's bytes.
    /// </summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <summary>
    /// Creates a machine id from its bytes, as stored in a license key.
    /// </summary>
    /// <param name="bytes">Exactly <see cref="Length"/> bytes.</param>
    /// <returns>The machine id.</returns>
    /// <exception cref="ArgumentException">The span is not <see cref="Length"/> bytes long.</exception>
    public static MachineId FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Length)
        {
            throw new ArgumentException($"Machine id must be {Length} bytes.", nameof(bytes));
        }

        return new MachineId(bytes.ToArray());
    }

    /// <summary>
    /// Derives an id from a raw OS identifier, scoped to one product so ids differ per product.
    /// </summary>
    /// <param name="rawIdentifier">The OS installation id, such as the Windows MachineGuid or /etc/machine-id.</param>
    /// <param name="productScope">The product code, so each product sees a different id on the same machine.</param>
    /// <returns>The machine id.</returns>
    public static MachineId FromRaw(string rawIdentifier, string productScope)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{productScope}|{rawIdentifier.Trim().ToLowerInvariant()}"));
        return new MachineId(hash[..Length]);
    }

    /// <summary>
    /// Parses the display form (XXXX-XXXX-XXXX-XXXX), ignoring case, spacing and look-alike characters.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="id">The machine id, or null when the text is not one.</param>
    /// <returns>True when the text is a machine id.</returns>
    public static bool TryParse(string? text, out MachineId? id)
    {
        id = null;
        if (!Base32.TryDecode(text, out var bytes) || bytes.Length != Length)
        {
            return false;
        }

        id = new MachineId(bytes);
        return true;
    }

    /// <summary>
    /// Formats the id for display, as XXXX-XXXX-XXXX-XXXX.
    /// </summary>
    /// <returns>The display form.</returns>
    public override string ToString() => Base32.Encode(_bytes, groupSize: 4);

    /// <summary>
    /// Compares two machine ids in constant time.
    /// </summary>
    /// <param name="other">The id to compare with.</param>
    /// <returns>True when both ids have the same bytes.</returns>
    public bool Equals(MachineId? other) => other is not null && CryptographicOperations.FixedTimeEquals(_bytes, other._bytes);

    /// <summary>
    /// Compares this id with another object.
    /// </summary>
    /// <param name="obj">The object to compare with.</param>
    /// <returns>True when the object is a machine id with the same bytes.</returns>
    public override bool Equals(object? obj) => Equals(obj as MachineId);

    /// <summary>
    /// Returns a hash code built from the id's first bytes.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => BitConverter.ToInt32(_bytes, 0);
}
