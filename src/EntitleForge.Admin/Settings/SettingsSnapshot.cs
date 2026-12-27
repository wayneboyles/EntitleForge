namespace EntitleForge.Admin.Settings;

/// <summary>
/// A settings section as it was when it was read.
/// </summary>
/// <typeparam name="T">The section.</typeparam>
/// <param name="Value">The values, decrypted. Defaults if nothing is stored yet.</param>
/// <param name="Version">Pass it back when saving. 0 if nothing is stored yet.</param>
/// <param name="UpdatedUtc">When it was last changed, or null if nothing is stored yet.</param>
/// <param name="UpdatedBy">Who last changed it, or null if nothing is stored yet.</param>
/// <param name="Unreadable">The names of sensitive settings that could not be decrypted, and are null in <paramref name="Value"/>.
/// This happens when the database is restored without its "dp-keys" folder.</param>
public sealed record SettingsSnapshot<T>(T Value, int Version, DateTime? UpdatedUtc, string? UpdatedBy, IReadOnlyList<string> Unreadable);
