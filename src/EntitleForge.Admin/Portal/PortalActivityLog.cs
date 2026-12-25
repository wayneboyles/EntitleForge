using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// Writes the customer portal's activity log, shown to staff on the Portal activity page.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class PortalActivityLog(IDbContextFactory<AdminDbContext> dbFactory, TimeProvider time, ILogger<PortalActivityLog> logger)
{
    /// <summary>
    /// Records an event. <paramref name="http"/> supplies the address and browser; <paramref name="ipAddress"/> is for
    /// events recorded away from the request (the background email sender). Never throws: a failed write is logged,
    /// so the customer's sign-in or download still works.
    /// </summary>
    /// <param name="kind">What happened.</param>
    /// <param name="email">The customer's normalized address.</param>
    /// <param name="http">The request, for the address and browser; null away from a request.</param>
    /// <param name="licenseId">The license concerned, if any.</param>
    /// <param name="detail">Optional details.</param>
    /// <param name="ipAddress">The source address, when <paramref name="http"/> is null.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the event is recorded (or the failure logged).</returns>
    public async Task RecordAsync(PortalActivityKind kind, string email, HttpContext? http, Guid? licenseId = null, string? detail = null,
        string? ipAddress = null, CancellationToken ct = default)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            db.PortalActivity.Add(new PortalActivity
            {
                TimeUtc = time.GetUtcNow().UtcDateTime,
                Kind = kind,
                Email = email,
                LicenseId = licenseId,
                IpAddress = Truncate(ipAddress ?? http?.Connection.RemoteIpAddress?.ToString(), 64),
                UserAgent = Truncate(http?.Request.Headers.UserAgent.ToString(), 300),
                Detail = Truncate(detail, 500),
            });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
        {
            logger.LogError(ex, "Could not record customer portal activity {Kind}", kind);
        }
    }

    /// <summary>
    /// Deletes activity older than the retention period.
    /// </summary>
    /// <param name="retentionDays">How many days to keep; 0 or less keeps everything.</param>
    /// <param name="ct">Cancels the deletion.</param>
    /// <returns>A task that completes when old activity is deleted.</returns>
    public async Task PruneAsync(int retentionDays, CancellationToken ct)
    {
        if (retentionDays <= 0)
        {
            return;
        }

        var cutoff = time.GetUtcNow().UtcDateTime.AddDays(-retentionDays);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.PortalActivity.Where(a => a.TimeUtc < cutoff).ExecuteDeleteAsync(ct);
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= max ? value : value[..max];
}
