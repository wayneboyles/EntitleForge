using System.Security.Cryptography;
using System.Text;
using EntitleForge.Machines;

namespace EntitleForge.Hosting.Storage;

/// <summary>
/// Linux and other platforms: AES-256-GCM with a key derived from the machine id.
/// </summary>
/// <remarks>
/// Linux has no system-wide equivalent of DPAPI. This stops the file from working on another machine
/// and from being read or edited casually. It is not a secret: the key is derived from the
/// Machine ID, which the app shows to its users and sends to the license server. The real protections are:
/// (1) the file is mode 0600 in a 0700 folder owned by the service account, and
/// (2) the key inside is signed, so any edit makes it invalid.
/// </remarks>
/// <param name="machineId">This machine's id, from which the encryption key is derived.</param>
/// <param name="productCode">The product code, mixed into the key so each product's file is sealed separately.</param>
public sealed class MachineBoundAesSealer(MachineId machineId, string productCode) : IDataSealer
{
    private const int NonceSize = 12, TagSize = 16;
    private readonly byte[] _info = Encoding.UTF8.GetBytes($"{productCode}/license-store/v1");

    /// <summary>
    /// How the data is protected, for display.
    /// </summary>
    public string Description => "AES-256-GCM (machine-bound key)";

    /// <summary>
    /// Encrypts data with AES-256-GCM under a key derived from the machine id.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <returns>The nonce, tag and ciphertext.</returns>
    public byte[] Seal(byte[] plaintext)
    {
        var output = new byte[NonceSize + TagSize + plaintext.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(DeriveKey(), TagSize);
        aes.Encrypt(nonce, plaintext, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return output;
    }

    /// <summary>
    /// Decrypts data sealed by <see cref="Seal"/> on this machine.
    /// </summary>
    /// <param name="sealedData">The nonce, tag and ciphertext.</param>
    /// <returns>The original data.</returns>
    /// <exception cref="CryptographicException">The data is truncated, damaged or was sealed on another machine.</exception>
    public byte[] Unseal(byte[] sealedData)
    {
        if (sealedData.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("License store is truncated.");
        }

        var plaintext = new byte[sealedData.Length - NonceSize - TagSize];
        using var aes = new AesGcm(DeriveKey(), TagSize);
        aes.Decrypt(sealedData.AsSpan(0, NonceSize), sealedData.AsSpan(NonceSize + TagSize), sealedData.AsSpan(NonceSize, TagSize), plaintext);
        return plaintext;
    }

    private byte[] DeriveKey() => HKDF.DeriveKey(HashAlgorithmName.SHA256, machineId.Bytes.ToArray(), 32, salt: _info, info: _info);
}
