namespace EntitleForge.Admin.Status;

/// <summary>
/// What the status page shows about a file or folder.
/// </summary>
/// <param name="Name">What it is, such as "Data folder".</param>
/// <param name="Description">What it is for.</param>
/// <param name="Path">The full path.</param>
/// <param name="Exists">True if it exists and this account can see it.</param>
/// <param name="CanWrite">True if the app can write to it.</param>
/// <param name="MustWrite">True if the app doesn't work properly when it can't write to it.</param>
/// <param name="SizeBytes">The size, including subfolders, or null if it doesn't exist.</param>
public sealed record PathStatus(string Name, string Description, string Path, bool Exists, bool CanWrite, bool MustWrite, long? SizeBytes);
