using System.Text.Json.Serialization;

namespace EntitleForge.Checks;

/// <summary>
/// What the license server says about a license in its answer to a check.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LicenseCheckVerdict>))]
public enum LicenseCheckVerdict
{
    /// <summary>
    /// The license is in good standing. (Expiry is still checked by the app from the key itself.)
    /// </summary>
    Valid = 1,

    /// <summary>
    /// The license was revoked.
    /// </summary>
    Revoked,

    /// <summary>
    /// This key was replaced, for example because the license was moved to another machine.
    /// </summary>
    Replaced,

    /// <summary>
    /// The server has no such license.
    /// </summary>
    Unknown,
}
