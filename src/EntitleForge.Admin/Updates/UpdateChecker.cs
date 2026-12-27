using System.Net.Http.Json;
using System.Text.Json;

using EntitleForge.Admin.Utils;

using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Updates;

/// <summary>
/// Asks GitHub once a day whether a newer version of EntitleForge is released. It only tells; it never downloads or installs anything.
/// </summary>
/// <param name="clients">Creates the HTTP client.</param>
/// <param name="options">Whether to check.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class UpdateChecker(IHttpClientFactory clients, IOptions<UpdateOptions> options, TimeProvider time, ILogger<UpdateChecker> logger) : BackgroundService
{
    /// <summary>
    /// The page with all releases.
    /// </summary>
    public const string ReleasesUrl = "https://github.com/wayneboyles/EntitleForge/releases";

    // Leaves out drafts and prereleases.
    private const string LatestReleaseUrl = "https://api.github.com/repos/wayneboyles/EntitleForge/releases/latest";

    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private volatile string? _availableVersion;

    /// <summary>
    /// Gets the newer version that is available, or null if there is none or it isn't known.
    /// </summary>
    public string? AvailableVersion => _availableVersion;

    /// <summary>
    /// Asks GitHub for the latest release and updates <see cref="AvailableVersion"/>.
    /// </summary>
    /// <param name="currentVersion">The version of this app.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>False if there was no usable answer. What was known before is kept then.</returns>
    public async Task<bool> CheckAsync(string currentVersion, CancellationToken ct)
    {
        try
        {
            using var client = clients.CreateClient(nameof(UpdateChecker));
            var release = await client.GetFromJsonAsync<JsonElement>(LatestReleaseUrl, ct);

            // Only a real version gets through, so nothing else in the answer can end up on a page.
            if (!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var latest)
                || !Version.TryParse(currentVersion.Split('-')[0], out var current))
            {
                return false;
            }

            _availableVersion = latest > current ? latest.ToString() : null;
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Expected on servers without internet access, so not a warning.
            logger.LogDebug(ex, "Could not check for a newer version");
            return false;
        }
    }

    /// <summary>
    /// Checks at startup and then once a day, or after an hour if there was no answer.
    /// </summary>
    /// <param name="stoppingToken">Signals that the app is stopping.</param>
    /// <returns>A task that completes when the app stops.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (options.Value.Check)
        {
            var answered = await CheckAsync(AppVersion.Current, stoppingToken);
            await Task.Delay(answered ? Interval : RetryInterval, time, stoppingToken);
        }
    }
}
