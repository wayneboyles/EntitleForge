using EntitleForge.Products;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EntitleForge.Hosting;

/// <summary>
/// Re-checks the license on a timer, so an expiry takes effect in a long-running service without a restart.
/// When the product checks licenses online, it also confirms the license with the server whenever a check is due
/// (at startup and then every <see cref="OnlineLicenseCheck.Interval"/>; after a failure, again at the next tick).
/// </summary>
/// <param name="license">The license state to refresh.</param>
/// <param name="options">Licensing settings, for <see cref="LicensingOptions.RevalidateInterval"/>.</param>
/// <param name="logger">The logger.</param>
public sealed class LicenseMonitor(LicenseService license, IOptions<LicensingOptions> options, ILogger<LicenseMonitor> logger)
    : BackgroundService
{
    /// <summary>
    /// Runs the re-check loop until the app stops.
    /// </summary>
    /// <param name="stoppingToken">Signals that the app is stopping.</param>
    /// <returns>A task that completes when the loop ends.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tick = options.Value.RevalidateInterval;
        if (license.Product.OnlineCheck is { } check && check.Interval < tick)
        {
            tick = check.Interval;
        }

        await CheckOnlineIfDueAsync(stoppingToken);
        using var timer = new PeriodicTimer(tick);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { license.Refresh(); }
            catch (Exception ex) { logger.LogError(ex, "License re-check failed"); }
            await CheckOnlineIfDueAsync(stoppingToken);
        }
    }

    private async Task CheckOnlineIfDueAsync(CancellationToken ct)
    {
        try
        {
            if (license.IsCheckDue())
            {
                await license.CheckOnlineAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { logger.LogError(ex, "Online license check failed"); }
    }
}
