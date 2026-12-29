using EntitleForge.Admin.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Data;

/// <summary>
/// Reusable license queries.
/// </summary>
public static class QueryExtensions
{
    /// <summary>
    /// How many days before its expiry date a license counts as expiring soon.
    /// </summary>
    public const int ExpiringSoonDays = 30;

    /// <summary>
    /// Loads licenses with everything the license tables display: customer, product and its editions. Not tracked.
    /// </summary>
    /// <param name="q">The licenses to load.</param>
    /// <returns>The query with the includes applied.</returns>
    public static IQueryable<IssuedLicense> ForDisplay(this IQueryable<IssuedLicense> q) =>
        q.AsNoTracking().Include(l => l.Customer).Include(l => l.Product).ThenInclude(p => p.Editions).AsSplitQuery();

    /// <summary>
    /// Keeps the licenses in a group. Works in the database and on loaded licenses, so that counts and lists always agree.
    /// </summary>
    /// <param name="q">The licenses to filter.</param>
    /// <param name="filter">The group.</param>
    /// <param name="utcNow">The time to evaluate at (UTC).</param>
    /// <returns>The filtered licenses.</returns>
    public static IQueryable<IssuedLicense> WithStatus(this IQueryable<IssuedLicense> q, LicenseFilter filter, DateTime utcNow)
    {
        var soon = utcNow.AddDays(ExpiringSoonDays);
        return filter switch
        {
            LicenseFilter.Active => q.Where(l => l.RevokedUtc == null && (l.ExpiresUtc == null || l.ExpiresUtc > utcNow)),
            LicenseFilter.Expiring => q.Where(l => l.RevokedUtc == null && l.ExpiresUtc > utcNow && l.ExpiresUtc <= soon),
            LicenseFilter.Awaiting => q.Where(l => l.RevokedUtc == null && (l.ExpiresUtc == null || l.ExpiresUtc > utcNow)
                && l.CustomerRegistersMachine && l.MachineId == null),
            LicenseFilter.Expired => q.Where(l => l.RevokedUtc == null && l.ExpiresUtc <= utcNow),
            LicenseFilter.Revoked => q.Where(l => l.RevokedUtc != null),
            _ => throw new ArgumentOutOfRangeException(nameof(filter)),
        };
    }
}
