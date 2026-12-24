namespace EntitleForge.Tests.Fakes;

/// <summary>
/// A path for a throwaway folder. It does not exist until something creates it, and is deleted afterwards.
/// </summary>
internal sealed class TemporaryFolder : IDisposable
{
    /// <summary>
    /// The folder's full path.
    /// </summary>
    public string Path { get; } =
        System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"entitleforge-tests-{Guid.NewGuid():N}"));

    /// <summary>
    /// Deletes the folder, if it was created.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
