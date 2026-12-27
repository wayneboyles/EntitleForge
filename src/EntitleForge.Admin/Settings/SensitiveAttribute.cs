namespace EntitleForge.Admin.Settings;

/// <summary>
/// Marks a text setting that <see cref="SettingsStore"/> must encrypt in the database. Renaming the property makes the
/// stored value unreadable.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SensitiveAttribute : Attribute;
