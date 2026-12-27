---
title: Worker service
description: License an app without a web interface, with the key in its configuration.
---

An app without a web interface only needs the `EntitleForge` library. The license key comes from the configuration instead of a page.

## Program.cs

```csharp
using AcmeOps;
using AcmeOps.Licensing;
using EntitleForge.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
builder.Services.AddHostedService<Worker>();

await builder.Build().RunAsync();
```

## Worker.cs

```csharp
using AcmeOps.Licensing;
using EntitleForge.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AcmeOps;

/// <summary>
/// Creates the scheduled reports while the license allows it.
/// </summary>
/// <param name="license">The app's license state.</param>
/// <param name="configuration">The app's configuration, for the license key.</param>
/// <param name="logger">The logger.</param>
public sealed class Worker(LicenseService license, IConfiguration configuration, ILogger<Worker> logger) : BackgroundService
{
    /// <summary>
    /// Activates the configured key when needed, then works until the service stops.
    /// </summary>
    /// <param name="stoppingToken">Signals that the service is stopping.</param>
    /// <returns>A task that completes when the service stops.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!license.IsLicensed && configuration["LicenseKey"] is { Length: > 0 } key)
        {
            var result = await license.ActivateAsync(key, stoppingToken);
            logger.LogInformation("License: {Message} Machine ID: {MachineId}", result.Message, license.Machine.Id);
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            if (license.IsEnabled(Feature.Reports))
            {
                logger.LogInformation("Creating reports");
            }
            else
            {
                logger.LogWarning("Reports are paused: {Message}", license.Current.Message);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
```

The worker checks the license on every round, not once at the start. It pauses when the license expires. To renew, set the new key and restart the service.

## Give it the key

Set `LicenseKey` where the service gets its configuration. For a systemd service, use a file that only root can read:

```ini
[Service]
EnvironmentFile=/etc/acme-ops/license.env
StateDirectory=acme-ops
```

```bash
# /etc/acme-ops/license.env, mode 0600
LicenseKey=AIAQC-AFOQZ-...
```

The key is only needed when it changes. After the first start the service uses its [stored license](../guides/storage-and-machine-ids.md).
