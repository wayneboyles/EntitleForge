namespace EntitleForge.Admin.Portal;

/// <summary>
/// Sends the sign-in emails queued in <see cref="PortalSignInQueue"/>, one at a time, in the background.
/// </summary>
/// <param name="queue">The queued requests.</param>
/// <param name="service">Handles each request.</param>
/// <param name="logger">The logger.</param>
public sealed class PortalSignInWorker(PortalSignInQueue queue, PortalSignInService service, ILogger<PortalSignInWorker> logger) : BackgroundService
{
    /// <summary>
    /// Handles queued requests until the app stops. A request that fails is logged and the next one is handled.
    /// </summary>
    /// <param name="stoppingToken">Signals that the app is stopping.</param>
    /// <returns>A task that completes when the app stops.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                timeout.CancelAfter(TimeSpan.FromMinutes(1));
                await service.ProcessAsync(request, timeout.Token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not send a customer portal sign-in email. Check the Email settings.");
            }
        }
    }
}
