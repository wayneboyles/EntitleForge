using EntitleForge.Admin.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Data;

/// <summary>
/// Reusable license queries.
/// </summary>
public static class QueryExtensions
{
    /// <summary>
    /// Loads licenses with everything the license tables display: customer, product and its editions. Not tracked.
    /// </summary>
    /// <param name="q">The licenses to load.</param>
    /// <returns>The query with the includes applied.</returns>
    public static IQueryable<IssuedLicense> ForDisplay(this IQueryable<IssuedLicense> q) =>
        q.AsNoTracking().Include(l => l.Customer).Include(l => l.Product).ThenInclude(p => p.Editions).AsSplitQuery();
}