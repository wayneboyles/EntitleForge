using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EntitleForge.Serialization;

namespace EntitleForge.Checks;

/// <summary>
/// Signs and verifies license check answers with the product's signing keys, the same keys that sign license keys.
/// The app already trusts those, so a fake server (or a hosts-file redirect) can't say "valid".
/// </summary>
public static class LicenseCheckSigning
{
    // Prefixed before signing, so a signed check answer can never be mistaken for a license key or anything else.
    private static readonly byte[] Domain = Encoding.ASCII.GetBytes("applicensing/license-check/v1\n");
    private const int MaxPayloadChars = 4096;

    /// <summary>
    /// Creates a random nonce for a <see cref="LicenseCheckRequest"/>.
    /// </summary>
    /// <returns>16 random bytes, Base64-encoded.</returns>
    public static string NewNonce() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// Signs an answer with one of the product's signing keys.
    /// </summary>
    /// <param name="answer">The answer to sign.</param>
    /// <param name="keyId">The id of <paramref name="signingKey"/> within the product.</param>
    /// <param name="signingKey">The product's ECDSA P-256 private key.</param>
    /// <returns>The signed answer, ready to send.</returns>
    public static SignedLicenseCheck Sign(LicenseCheckAnswer answer, byte keyId, ECDsa signingKey)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(answer, LicenseCheckJson.Default.LicenseCheckAnswer);
        var signature = signingKey.SignData((byte[])[.. Domain, .. payload], HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return new(keyId, Convert.ToBase64String(payload), Convert.ToBase64String(signature));
    }

    /// <summary>
    /// Returns the answer only when it is signed by a trusted key and answers <paramref name="request"/>
    /// (same product, license, machine and nonce, and a known verdict). Anything else returns null; it never throws.
    /// </summary>
    /// <param name="response">The signed answer received from the server.</param>
    /// <param name="request">The request it should answer.</param>
    /// <param name="trustedKeys">Key id to SubjectPublicKeyInfo (DER) bytes, for the product's trusted signing keys.</param>
    /// <returns>The verified answer, or null.</returns>
    public static LicenseCheckAnswer? Verify(SignedLicenseCheck? response, LicenseCheckRequest request, IReadOnlyDictionary<byte, byte[]> trustedKeys)
    {
        if (response is not { Payload: { Length: > 0 and <= MaxPayloadChars }, Signature: { Length: > 0 and <= MaxPayloadChars } }
            || !trustedKeys.TryGetValue(response.KeyId, out var spki))
        {
            return null;
        }

        try
        {
            var payload = Convert.FromBase64String(response.Payload);
            var signature = Convert.FromBase64String(response.Signature);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(spki, out _);
            if (!ecdsa.VerifyData((byte[])[.. Domain, .. payload], signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            {
                return null;
            }

            var answer = JsonSerializer.Deserialize(payload, LicenseCheckJson.Default.LicenseCheckAnswer);
            return answer is { Nonce: not null }
                && answer.ProductId == request.ProductId
                && answer.LicenseId == request.LicenseId
                && Enum.IsDefined(answer.Verdict)
                && string.Equals(answer.MachineId, request.MachineId, StringComparison.Ordinal)
                && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(answer.Nonce), Encoding.UTF8.GetBytes(request.Nonce ?? ""))
                ? answer : null;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
