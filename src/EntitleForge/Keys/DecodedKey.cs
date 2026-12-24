namespace EntitleForge.Keys;

/// <summary>
/// A license key split into its contents, the bytes that were signed and the signature. Not yet verified.
/// </summary>
/// <param name="License">The license the key describes.</param>
/// <param name="SignedPayload">The bytes the signature covers.</param>
/// <param name="Signature">The ECDSA P-256 signature (IEEE P1363 r||s).</param>
public sealed record DecodedKey(LicenseData License, byte[] SignedPayload, byte[] Signature);
