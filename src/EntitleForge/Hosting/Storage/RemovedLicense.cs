using EntitleForge.Checks;

namespace EntitleForge.Hosting.Storage;

/// <summary>
/// What is remembered about a license that is no longer the active one.
/// </summary>
/// <param name="LicenseId">The license's id.</param>
/// <param name="ConfirmedUtc">When the license server last confirmed it, or when its grace period started.</param>
/// <param name="Verdict">The server's last answer when it was not "valid".</param>
public sealed record RemovedLicense(Guid LicenseId, DateTimeOffset? ConfirmedUtc, LicenseCheckVerdict? Verdict);
