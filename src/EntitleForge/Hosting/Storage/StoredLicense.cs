using EntitleForge.Checks;

namespace EntitleForge.Hosting.Storage;

/// <summary>
/// What is kept on disk: the key text, plus timestamps used to detect the clock being moved back.
/// </summary>
/// <param name="Key">The active key, or null after the license was removed (the rest is kept, see <paramref name="Removed"/>).</param>
/// <param name="ActivatedUtc">When the key was first activated on this installation.</param>
/// <param name="LastSeenUtc">The latest time this installation has seen. Kept when a license is removed, so removing and
/// re-entering a key doesn't reset the clock check.</param>
/// <param name="ConfirmedUtc">
/// Online checks only: when the license server last confirmed the license (or, before the first successful check,
/// when the grace period started). Null in files written before online checks existed.
/// </param>
/// <param name="Verdict">
/// Online checks only: the server's last answer when it was not "valid" (revoked, replaced, unknown). Kept on disk,
/// so blocking the network afterwards does not bring a revoked license back.
/// </param>
/// <param name="Removed">
/// Online checks only: licenses this installation had before, with their last confirmation and verdict. Re-entering one of
/// those keys picks its state up again, so removing and re-entering a key can't restart the grace period or clear a revocation.
/// </param>
public sealed record StoredLicense(string? Key, DateTimeOffset ActivatedUtc, DateTimeOffset LastSeenUtc,
    DateTimeOffset? ConfirmedUtc = null, LicenseCheckVerdict? Verdict = null, IReadOnlyList<RemovedLicense>? Removed = null)
{
    /// <summary>
    /// True when a key is stored (it hasn't been removed).
    /// </summary>
    public bool HasKey => !string.IsNullOrWhiteSpace(Key);
}
