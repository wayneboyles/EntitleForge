namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// What a customer did in the portal (<see cref="PortalActivity.Kind"/>). Stored as its number: never renumber.
/// </summary>
public enum PortalActivityKind
{
    /// <summary>
    /// A sign-in code was emailed.
    /// </summary>
    CodeSent = 1,

    /// <summary>
    /// The hourly limit of codes for the address was reached; no email was sent.
    /// </summary>
    CodeLimitReached = 2,

    /// <summary>
    /// The customer signed in.
    /// </summary>
    SignedIn = 3,

    /// <summary>
    /// A wrong sign-in code was typed.
    /// </summary>
    WrongCode = 4,

    /// <summary>
    /// The customer signed out.
    /// </summary>
    SignedOut = 5,

    /// <summary>
    /// The customer downloaded a license file.
    /// </summary>
    LicenseDownloaded = 6,

    /// <summary>
    /// The customer registered a machine for a license.
    /// </summary>
    MachineRegistered = 7,

    /// <summary>
    /// The customer moved a license to another machine.
    /// </summary>
    MachineChanged = 8,

    /// <summary>
    /// A machine registration or move was refused.
    /// </summary>
    MachineRefused = 9,
}
