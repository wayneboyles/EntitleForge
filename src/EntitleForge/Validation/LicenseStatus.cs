namespace EntitleForge.Validation;

/// <summary>
/// The outcome of checking a license key.
/// </summary>
public enum LicenseStatus
{
    /// <summary>
    /// No key has been entered.
    /// </summary>
    NotActivated,

    /// <summary>
    /// The key is genuine, for this product and machine, and has not expired.
    /// </summary>
    Valid,

    /// <summary>
    /// The text is not a license key, or is damaged.
    /// </summary>
    Malformed,

    /// <summary>
    /// The key is for a different product.
    /// </summary>
    WrongProduct,

    /// <summary>
    /// Signed by a key this build does not trust.
    /// </summary>
    UnknownSigningKey,

    /// <summary>
    /// The key was altered or forged.
    /// </summary>
    InvalidSignature,

    /// <summary>
    /// The license has expired.
    /// </summary>
    Expired,

    /// <summary>
    /// The key is bound to a different machine.
    /// </summary>
    WrongMachine,

    /// <summary>
    /// The system clock appears to have been moved backwards.
    /// </summary>
    ClockTampered,

    /// <summary>
    /// The license server says the license was revoked (online checks only).
    /// </summary>
    Revoked,

    /// <summary>
    /// The license server says this key was replaced, e.g. the license moved to another machine (online checks only).
    /// </summary>
    Replaced,

    /// <summary>
    /// The license could not be confirmed with the license server within the grace period (online checks only).
    /// </summary>
    CheckOverdue,
}
