namespace EntitleForge.Admin.Settings;

/// <summary>
/// A group of settings kept in the database by <see cref="SettingsStore"/>. The properties' initial values are the
/// defaults. Only simple properties (text, numbers, true/false and enums) are allowed. Mark secrets with <see cref="SensitiveAttribute"/>.
/// </summary>
public interface ISettingsSection
{
    /// <summary>
    /// The section's name in the database. Permanent: it is also part of what the sensitive values are encrypted with.
    /// </summary>
    static abstract string SectionName { get; }
}
