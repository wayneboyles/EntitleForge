namespace EntitleForge.Admin.Updates;

/// <summary>
/// The <c>Updates</c> section of the settings.
/// </summary>
public sealed class UpdateOptions
{
    /// <summary>
    /// Gets or sets whether to ask GitHub once a day for a newer release. Turn it off for servers that must not contact the internet.
    /// </summary>
    public bool Check { get; set; } = true;
}
