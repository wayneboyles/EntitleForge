using EntitleForge.Hosting.Storage;

namespace EntitleForge.Testing;

/// <summary>
/// Keeps the license in memory. Give the same store to a second service to act out a restart.
/// </summary>
internal sealed class MemoryLicenseStore : ILicenseStore
{
    /// <summary>
    /// The stored license.
    /// </summary>
    public StoredLicense? Stored { get; set; }

    /// <summary>
    /// True to make every save fail, like a full or read-only disk.
    /// </summary>
    public bool FailSaves { get; set; }

    /// <summary>
    /// Always "memory".
    /// </summary>
    public string Location => "memory";

    /// <summary>
    /// Always "none".
    /// </summary>
    public string Protection => "none";

    /// <summary>
    /// Reads the stored license.
    /// </summary>
    /// <returns>The stored license, or null.</returns>
    public StoredLicense? Load() => Stored;

    /// <summary>
    /// Replaces the stored license.
    /// </summary>
    /// <param name="license">The license to store.</param>
    /// <exception cref="IOException"><see cref="FailSaves"/> is on.</exception>
    public void Save(StoredLicense license)
    {
        if (FailSaves)
        {
            throw new IOException("There is not enough space on the disk.");
        }

        Stored = license;
    }

    /// <summary>
    /// Forgets the stored license.
    /// </summary>
    public void Delete() => Stored = null;
}
