using EntitleForge.Hosting;
using EntitleForge.Products;
using EntitleForge.Testing;
using EntitleForge.Tests.Fakes;
using EntitleForge.Validation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EntitleForge.Tests.Hosting;

/// <summary>
/// Tests for <see cref="LicenseMonitor"/>. Its timer runs in real time, so these wait for a change instead of a fixed time.
/// </summary>
public sealed class LicenseMonitorTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// An expiry takes effect in a running app.
    /// </summary>
    [Fact]
    public async Task The_monitor_notices_an_expiry()
    {
        using var app = new TestInstallation();
        app.Service.Activate(app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(1))));
        app.Time.Now = FakeTime.Start.AddDays(2);

        await RunUntilChangedAsync(app.Service);

        Assert.Equal(LicenseStatus.Expired, app.Service.Current.Status);
    }

    /// <summary>
    /// A check that is due at startup is made without waiting for the first tick.
    /// </summary>
    [Fact]
    public async Task The_monitor_makes_a_due_check_at_startup()
    {
        FakeLicenseServer server = null!;
        using var app = new TestInstallation(new OnlineLicenseCheck { ServerUrl = new Uri("https://licensing.example.com/") },
            (vendor, time) => server = new FakeLicenseServer(vendor, time));
        app.Service.Activate(app.Vendor.Issue(TestVendor.CreateLicense()));
        server.Verdict = EntitleForge.Checks.LicenseCheckVerdict.Revoked;
        app.Time.Now = FakeTime.Start.AddDays(2);

        await RunUntilChangedAsync(app.Service, interval: TimeSpan.FromHours(1));

        Assert.Equal(LicenseStatus.Revoked, app.Service.Current.Status);
    }

    private static async Task RunUntilChangedAsync(LicenseService service, TimeSpan? interval = null)
    {
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Changed += () => changed.TrySetResult();
        var options = Options.Create(new LicensingOptions { RevalidateInterval = interval ?? TimeSpan.FromMilliseconds(20) });
        using var monitor = new LicenseMonitor(service, options, NullLogger<LicenseMonitor>.Instance);

        await monitor.StartAsync(Ct);
        await changed.Task.WaitAsync(Timeout, Ct);
        await monitor.StopAsync(Ct);
    }
}
