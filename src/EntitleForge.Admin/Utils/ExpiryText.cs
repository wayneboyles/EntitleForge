using EntitleForge.Admin.Data;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Says how soon a license expires, in words.
/// </summary>
public static class ExpiryText
{
    /// <summary>
    /// Describes an expiry date that is near.
    /// </summary>
    /// <param name="expiresUtc">When the license expires (UTC), or null for never.</param>
    /// <param name="utcNow">The current time (UTC).</param>
    /// <returns>"today", "tomorrow" or "in 12 days", or null if it has passed or isn't within <see cref="QueryExtensions.ExpiringSoonDays"/> days.</returns>
    public static string? IfSoon(DateTime? expiresUtc, DateTime utcNow)
    {
        if (expiresUtc is not { } expires || expires <= utcNow || expires > utcNow.AddDays(QueryExtensions.ExpiringSoonDays))
        {
            return null;
        }

        return (expires.Date - utcNow.Date).Days switch
        {
            0 => "today",
            1 => "tomorrow",
            var days => $"in {days} days",
        };
    }
}
