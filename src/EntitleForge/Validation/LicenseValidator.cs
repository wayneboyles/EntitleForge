using System.Collections.Frozen;
using System.Security.Cryptography;
using EntitleForge.Keys;
using EntitleForge.Machines;

namespace EntitleForge.Validation;

/// <summary>
/// Verifies keys for one product against the public keys a build trusts. Only public keys are needed here:
/// the app can check a key but can never create one.
/// </summary>
public sealed class LicenseValidator
{
    private readonly IReadOnlyDictionary<byte, byte[]> _trustedPublicKeys;

    /// <summary>
    /// Creates a validator for one product.
    /// </summary>
    /// <param name="productId">The product this app is. Keys for any other product are rejected.</param>
    /// <param name="trustedPublicKeys">Key id to SubjectPublicKeyInfo (DER) bytes, for this product's signing keys.</param>
    public LicenseValidator(ushort productId, IReadOnlyDictionary<byte, byte[]> trustedPublicKeys)
    {
        ArgumentNullException.ThrowIfNull(trustedPublicKeys);
        ProductId = productId;
        // A private copy: changing the caller's dictionary (or its byte arrays) later can't add a trusted key.
        _trustedPublicKeys = trustedPublicKeys.ToFrozenDictionary(k => k.Key, k => k.Value.ToArray());
    }

    /// <summary>
    /// The product whose keys this validator accepts.
    /// </summary>
    public ushort ProductId { get; }

    /// <summary>
    /// Checks a key: its format, product, signature, machine and expiry.
    /// </summary>
    /// <param name="key">The key text the user entered.</param>
    /// <param name="currentMachine">This machine's id; required to accept machine-bound keys.</param>
    /// <param name="now">Current UTC time.</param>
    /// <returns>The status, and the key's contents once its signature checked out.</returns>
    public LicenseValidationResult Validate(string? key, MachineId? currentMachine, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return new(LicenseStatus.NotActivated, null);
        }

        if (!LicenseKeyCodec.TryDecode(key, out var decoded) || decoded is null)
        {
            return new(LicenseStatus.Malformed, null);
        }

        var license = decoded.License;
        // Reported before the signature check so the user gets a helpful message. Nothing unverified is exposed.
        if (license.ProductId != ProductId)
        {
            return new(LicenseStatus.WrongProduct, null);
        }

        if (!_trustedPublicKeys.TryGetValue(license.KeyId, out var spki))
        {
            return new(LicenseStatus.UnknownSigningKey, null);
        }

        // A fresh ECDsa per call: instances are not guaranteed thread-safe, and validation is rare.
        using (var ecdsa = ECDsa.Create())
        {
            ecdsa.ImportSubjectPublicKeyInfo(spki, out _);
            if (!ecdsa.VerifyData(decoded.SignedPayload, decoded.Signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            {
                return new(LicenseStatus.InvalidSignature, null); // do not surface unverified contents
            }
        }

        if (license.MachineId is { } bound && !bound.Equals(currentMachine))
        {
            return new(LicenseStatus.WrongMachine, license);
        }

        if (license.IsExpired(now))
        {
            return new(LicenseStatus.Expired, license);
        }

        return new(LicenseStatus.Valid, license);
    }
}
