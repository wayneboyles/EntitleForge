namespace EntitleForge.Hosting;

/// <summary>
/// How the app's router treats a page whose feature is not licensed.
/// </summary>
public enum LockedPageMode
{
    /// <summary>
    /// Unlicensed pages act as if they do not exist (404 page, no menu entry).
    /// </summary>
    NotFound,

    /// <summary>
    /// Unlicensed pages show a "this feature requires activation" panel.
    /// </summary>
    Upsell,
}
