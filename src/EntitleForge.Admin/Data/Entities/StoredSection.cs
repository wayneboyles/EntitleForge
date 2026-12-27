using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// One section of the settings that Administrators change in the app, such as "Email". Read and written only by
/// <see cref="EntitleForge.Admin.Settings.SettingsStore"/>, which encrypts the sensitive values.
/// </summary>
public class StoredSection
{
    /// <summary>
    /// The section's permanent name.
    /// </summary>
    [Key, MaxLength(50)]
    public string Name { get; set; } = "";

    /// <summary>
    /// The values as a JSON object. Sensitive ones are encrypted.
    /// </summary>
    public string Json { get; set; } = "{}";

    /// <summary>
    /// Goes up by one with each change, so two people editing at once can't overwrite each other.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// When it was last changed (UTC).
    /// </summary>
    public DateTime UpdatedUtc { get; set; }

    /// <summary>
    /// Who last changed it.
    /// </summary>
    [MaxLength(256)]
    public string UpdatedBy { get; set; } = "";
}
