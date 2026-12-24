namespace EntitleForge.Hosting.Storage;

/// <summary>
/// Keeps the installation's license between runs.
/// </summary>
public interface ILicenseStore
{
    /// <summary>
    /// Where the license is kept, for display (such as the file path).
    /// </summary>
    string Location { get; }

    /// <summary>
    /// How the stored license is protected, for display.
    /// </summary>
    string Protection { get; }

    /// <summary>
    /// Reads the stored license.
    /// </summary>
    /// <returns>The stored license, or null when there is none or it can't be read.</returns>
    StoredLicense? Load();

    /// <summary>
    /// Replaces the stored license.
    /// </summary>
    /// <param name="license">The license state to store.</param>
    void Save(StoredLicense license);

    /// <summary>
    /// Deletes the stored license.
    /// </summary>
    void Delete();
}
