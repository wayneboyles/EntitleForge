namespace EntitleForge.Testing;

/// <summary>
/// The features of the made-up product the tests license, like the Feature enum in a generated ProductLicense.cs.
/// </summary>
[Flags]
public enum TestFeature : ulong
{
    /// <summary>
    /// No feature.
    /// </summary>
    None = 0,

    /// <summary>
    /// The first feature.
    /// </summary>
    Reports = 1UL << 0,

    /// <summary>
    /// The second feature.
    /// </summary>
    Analytics = 1UL << 1,

    /// <summary>
    /// The last possible feature bit, so a signed or 32-bit conversion anywhere would be noticed.
    /// </summary>
    Export = 1UL << 63,
}
