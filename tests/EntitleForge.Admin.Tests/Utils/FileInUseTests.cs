using EntitleForge.Admin.Utils;

namespace EntitleForge.Admin.Tests.Utils;

/// <summary>
/// Tests for <see cref="FileInUse"/>.
/// </summary>
public sealed class FileInUseTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private readonly string _folder = Directory.CreateTempSubdirectory("entitleforge-").FullName;

    /// <summary>
    /// Whether these tests can run. Elsewhere, an open file can always be deleted.
    /// </summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    private string Target => Path.Combine(_folder, "caddy.exe");

    private string Other => Path.Combine(_folder, "new.exe");

    /// <summary>
    /// Deletes the test's files.
    /// </summary>
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// The change works as soon as the other program closes the file.
    /// </summary>
    [Fact(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    public void Waits_until_the_file_is_free()
    {
        File.WriteAllText(Target, "old");
        var open = File.Open(Target, FileMode.Open, FileAccess.Read, FileShare.None);
        using var close = new Timer(_ => open.Dispose(), null, 500, Timeout.Infinite);

        FileInUse.Retry(() => File.Delete(Target), Long);

        Assert.False(File.Exists(Target));
    }

    /// <summary>
    /// A virus scanner that reads the file all the time doesn't stop the change.
    /// </summary>
    [Theory(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    [InlineData("copy")]
    [InlineData("delete")]
    public void A_scanner_does_not_get_in_the_way(string change)
    {
        File.WriteAllText(Target, "old");
        File.WriteAllText(Other, "new");
        using var scanner = File.Open(Target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        FileInUse.Retry(() =>
        {
            switch (change)
            {
                case "copy": File.Copy(Other, Target, overwrite: true); break;
                default: File.Delete(Target); break;
            }
        }, TimeSpan.Zero);

        Assert.Equal(change == "delete" ? null : "new", File.Exists(Target) ? File.ReadAllText(Target) : null);
    }

    /// <summary>
    /// A file that stays in use gives an error in the end.
    /// </summary>
    [Fact(SkipUnless = nameof(IsWindows), Skip = "Windows only")]
    public void Gives_up_after_the_timeout()
    {
        File.WriteAllText(Target, "old");
        using var open = File.Open(Target, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Throws<IOException>(() => FileInUse.Retry(() => File.Delete(Target), TimeSpan.FromMilliseconds(300)));
    }

    /// <summary>
    /// An error that waiting can't solve is reported at once.
    /// </summary>
    [Fact]
    public void Other_errors_are_not_tried_again()
    {
        var tries = 0;

        Assert.Throws<FileNotFoundException>(() => FileInUse.Retry(() =>
        {
            tries++;
            throw new FileNotFoundException();
        }, Long));

        Assert.Equal(1, tries);
    }
}
