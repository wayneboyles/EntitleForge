using EntitleForge.Keys;

namespace EntitleForge.Validation;

/// <summary>
/// The result of checking a license key: its status and, once the signature checked out, its contents.
/// </summary>
/// <param name="Status">Why the key is or isn't accepted.</param>
/// <param name="License">The key's contents. Null when nothing verified can be shown, such as for a forged key.</param>
public sealed record LicenseValidationResult(LicenseStatus Status, LicenseData? License)
{
    /// <summary>
    /// True when the license may be used (<see cref="LicenseStatus.Valid"/>).
    /// </summary>
    public bool IsValid => Status == LicenseStatus.Valid;

    /// <summary>
    /// A message describing the status, suitable for showing to the user.
    /// </summary>
    public string Message => Status switch
    {
        LicenseStatus.NotActivated => "No license key has been entered.",
        LicenseStatus.Valid => "License is valid.",
        LicenseStatus.Malformed => "That is not a valid license key. Check that it was copied completely.",
        LicenseStatus.WrongProduct => "This license key is for a different product.",
        LicenseStatus.UnknownSigningKey => "This key was not issued for this version of the application.",
        LicenseStatus.InvalidSignature => "The license key is invalid or has been altered.",
        LicenseStatus.Expired => $"This license expired on {License?.ExpiresUtc:yyyy-MM-dd}.",
        LicenseStatus.WrongMachine => "This license key was issued for a different machine.",
        LicenseStatus.ClockTampered => "The system clock appears to have been set back. Correct the date and time.",
        LicenseStatus.Revoked => "This license has been revoked. Contact your vendor.",
        LicenseStatus.Replaced => "This license key has been replaced by a newer one (for example, the license was moved to another machine). Enter the new key.",
        LicenseStatus.CheckOverdue => "The license could not be confirmed with the license server for too long. Connect to the internet, then check again on this page.",
        _ => Status.ToString(),
    };
}
