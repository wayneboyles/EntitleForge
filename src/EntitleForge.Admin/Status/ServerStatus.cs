namespace EntitleForge.Admin.Status;

/// <summary>
/// What the status page shows about this server.
/// </summary>
/// <param name="Version">The app's version.</param>
/// <param name="OperatingSystem">The operating system and processor type.</param>
/// <param name="Runtime">The .NET version.</param>
/// <param name="RunsAs">How the app was started, such as "Windows service".</param>
/// <param name="Account">The account the app runs as.</param>
/// <param name="InContainer">True in a container, where the paths are not those of the computer it runs on.</param>
/// <param name="FreeBytes">The free space on the data folder's disk, or null if it can't be found out.</param>
/// <param name="Paths">The app's files and folders.</param>
public sealed record ServerStatus(string Version, string OperatingSystem, string Runtime, string RunsAs, string Account, bool InContainer,
    long? FreeBytes, IReadOnlyList<PathStatus> Paths);
