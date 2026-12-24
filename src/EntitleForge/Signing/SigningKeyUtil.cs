using System.Security.Cryptography;

namespace EntitleForge.Signing;

/// <summary>
/// Helpers for creating and exporting ECDSA P-256 signing keys.
/// </summary>
public static class SigningKeyUtil
{
    // How every P-256 SubjectPublicKeyInfo starts: the algorithm (ecPublicKey), the curve (1.2.840.10045.3.1.7) and an uncompressed point.
    private static readonly byte[] P256PublicKeyPrefix = Convert.FromHexString("3059301306072A8648CE3D020106082A8648CE3D03010703420004");

    /// <summary>
    /// Creates a new ECDSA P-256 key pair.
    /// </summary>
    /// <returns>The new key. The caller must dispose it.</returns>
    public static ECDsa Generate() => ECDsa.Create(ECCurve.NamedCurves.nistP256);

    /// <summary>
    /// Exports the private key as PKCS#8 (DER).
    /// </summary>
    /// <param name="key">The key to export.</param>
    /// <returns>The PKCS#8 bytes. Clear them once they are no longer needed.</returns>
    public static byte[] ExportPrivate(ECDsa key) => key.ExportPkcs8PrivateKey();

    /// <summary>
    /// Exports the public key as SubjectPublicKeyInfo (DER).
    /// </summary>
    /// <param name="key">The key to export.</param>
    /// <returns>The SubjectPublicKeyInfo bytes.</returns>
    public static byte[] ExportPublic(ECDsa key) => key.ExportSubjectPublicKeyInfo();

    /// <summary>
    /// Checks whether a key is on the P-256 curve. Its size alone doesn't tell: other curves, such as secp256k1, also have 256-bit keys.
    /// </summary>
    /// <param name="key">The key to check; the public part is enough.</param>
    /// <returns>True when the key is ECDSA P-256.</returns>
    public static bool IsP256(ECDsa key) => key.KeySize == 256 && ExportPublic(key).AsSpan().StartsWith(P256PublicKeyPrefix);

    /// <summary>
    /// Imports a PKCS#8 private key, accepting only ECDSA P-256.
    /// </summary>
    /// <param name="pkcs8">The PKCS#8 (DER) bytes.</param>
    /// <returns>The key. The caller must dispose it.</returns>
    /// <exception cref="CryptographicException">The bytes are not an ECDSA P-256 private key.</exception>
    public static ECDsa ImportPrivate(byte[] pkcs8)
    {
        var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(pkcs8, out _);
        if (!IsP256(key))
        {
            key.Dispose();
            throw new CryptographicException("Signing key must be ECDSA P-256.");
        }

        return key;
    }

    /// <summary>
    /// Builds the C# line to paste into the application's TrustedKeys table.
    /// </summary>
    /// <param name="keyId">The signing key's id within its product.</param>
    /// <param name="spki">The public key (SubjectPublicKeyInfo, DER).</param>
    /// <param name="name">The key's name, written as a trailing comment.</param>
    /// <returns>The line of C#.</returns>
    public static string ToTrustedKeyLine(byte keyId, byte[] spki, string name) =>
        $"[{keyId}] = Convert.FromBase64String(\"{Convert.ToBase64String(spki)}\"), // {name}";

    /// <summary>
    /// Builds a short fingerprint for identifying a public key in the UI.
    /// </summary>
    /// <param name="spki">The public key (SubjectPublicKeyInfo, DER).</param>
    /// <returns>The first 8 bytes of the key's SHA-256 hash, as hex.</returns>
    public static string Fingerprint(byte[] spki) => Convert.ToHexString(SHA256.HashData(spki), 0, 8);
}
