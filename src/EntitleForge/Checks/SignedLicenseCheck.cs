namespace EntitleForge.Checks;

/// <summary>
/// What travels over the wire: the answer as JSON (Base64) and an ECDSA signature by one of the product's signing keys.
/// </summary>
/// <param name="KeyId">The id of the product signing key that signed the answer.</param>
/// <param name="Payload">The <see cref="LicenseCheckAnswer"/> as JSON, Base64-encoded.</param>
/// <param name="Signature">The ECDSA P-256 signature over the payload, Base64-encoded.</param>
public sealed record SignedLicenseCheck(byte KeyId, string Payload, string Signature);
