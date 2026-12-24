namespace EntitleForge.Testing;

/// <summary>
/// A clock the test moves by hand.
/// </summary>
internal sealed class FakeTime : TimeProvider
{
    /// <summary>
    /// What the clock shows at first.
    /// </summary>
    public static readonly DateTimeOffset Start = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The current time.
    /// </summary>
    public DateTimeOffset Now { get; set; } = Start;

    /// <summary>
    /// Returns the current time.
    /// </summary>
    /// <returns>The value of <see cref="Now"/>.</returns>
    public override DateTimeOffset GetUtcNow() => Now;
}
