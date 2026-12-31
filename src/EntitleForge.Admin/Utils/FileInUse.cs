using System.Diagnostics;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Changes files that another program may have open for a moment, such as a virus scanner or a program that is just ending.
/// </summary>
/// <remarks>
/// Tries the change itself, instead of first checking that nobody has the file open. That check fails when a scanner reads the
/// file, although the change would work: a file that is being scanned can be deleted, and copied over. It can't be the target of a
/// move, so use a copy instead.
/// </remarks>
public static class FileInUse
{
    // ERROR_SHARING_VIOLATION, ERROR_LOCK_VIOLATION and ERROR_USER_MAPPED_FILE.
    private static readonly int[] InUse = [unchecked((int)0x80070020), unchecked((int)0x80070021), unchecked((int)0x800704C8)];

    /// <summary>
    /// Runs a change to a file, and tries again while the file is in use.
    /// </summary>
    /// <param name="change">The change. Must be safe to run again after it failed.</param>
    /// <param name="timeout">When to give up. The last error is then thrown.</param>
    public static void Retry(Action change, TimeSpan timeout)
    {
        var wait = Stopwatch.StartNew();
        for (var pause = 100; ; pause = Math.Min(pause * 2, 2000))
        {
            try
            {
                change();
                return;
            }
            // Windows says "access denied" for the program of a process that is still ending.
            catch (Exception ex) when ((ex is UnauthorizedAccessException || (ex is IOException && InUse.Contains(ex.HResult))) && wait.Elapsed < timeout)
            {
                Thread.Sleep(pause);
            }
        }
    }
}
