using EntitleForge.Checks;
using EntitleForge.Hosting;
using EntitleForge.Hosting.Storage;
using EntitleForge.Keys;
using EntitleForge.Products;
using EntitleForge.Signing;
using EntitleForge.Testing;
using EntitleForge.Tests.Fakes;
using EntitleForge.Validation;

namespace EntitleForge.Tests.Hosting;

/// <summary>
/// Tests for <see cref="LicenseService"/> in a product that confirms licenses online: once a day, with 14 days of grace.
/// </summary>
public sealed class LicenseServiceOnlineTests : IDisposable
{
    private readonly TestInstallation _app;
    private FakeLicenseServer _server = null!;

    /// <summary>
    /// Installs the product with online checks on.
    /// </summary>
    public LicenseServiceOnlineTests()
    {
        var check = new OnlineLicenseCheck
        {
            ServerUrl = new Uri("https://licensing.example.com/"),
            Interval = TimeSpan.FromDays(1),
            GracePeriod = TimeSpan.FromDays(14),
        };
        _app = new TestInstallation(check, (vendor, time) => _server = new FakeLicenseServer(vendor, time));
    }

    private LicenseService Service => _app.Service;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _app.Dispose();

    /// <summary>
    /// Activation asks the server about this license on this machine.
    /// </summary>
    [Fact]
    public async Task Activation_confirms_the_key_with_the_server()
    {
        var license = TestVendor.CreateLicense();

        var result = await Service.ActivateAsync(_app.Vendor.Issue(license), Ct);

        Assert.True(result.IsValid);
        Assert.Equal(1, _server.Calls);
        Assert.Equal(license.LicenseId, _server.LastRequest!.LicenseId);
        Assert.Equal(TestVendor.ProductId, _server.LastRequest.ProductId);
        Assert.Equal(Service.Machine.Id.ToString(), _server.LastRequest.MachineId);
        Assert.Equal(FakeTime.Start, Service.LastConfirmedUtc);
        Assert.Equal(FakeTime.Start.AddDays(14), Service.ConfirmBeforeUtc);
        Assert.Null(Service.LastCheckError);
    }

    /// <summary>
    /// A key the server rejects is not activated.
    /// </summary>
    /// <param name="verdict">The server's verdict.</param>
    /// <param name="expected">The status shown.</param>
    [Theory]
    [InlineData(LicenseCheckVerdict.Revoked, LicenseStatus.Revoked)]
    [InlineData(LicenseCheckVerdict.Replaced, LicenseStatus.Replaced)]
    [InlineData(LicenseCheckVerdict.Unknown, LicenseStatus.Revoked)]
    public async Task Activation_refuses_a_key_the_server_rejects(LicenseCheckVerdict verdict, LicenseStatus expected)
    {
        _server.Verdict = verdict;

        var result = await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);

        Assert.Equal(expected, result.Status);
        Assert.False(Service.IsLicensed);
        Assert.Null(_app.Store.Stored);
    }

    /// <summary>
    /// A key that is bad by itself is refused without asking the server.
    /// </summary>
    [Fact]
    public async Task Activation_does_not_send_a_bad_key_to_the_server()
    {
        await Service.ActivateAsync("hello", Ct);

        Assert.Equal(0, _server.Calls);
    }

    /// <summary>
    /// Without a connection the key works for the grace period, and again after the next successful check.
    /// </summary>
    [Fact]
    public async Task The_grace_period_applies_while_the_server_is_unreachable()
    {
        _server.IsReachable = false;
        Assert.True((await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct)).IsValid);
        Assert.NotNull(Service.LastCheckError);

        _app.Time.Now = FakeTime.Start.AddDays(14);
        Assert.Equal(LicenseCheckOutcome.Failed, await Service.CheckOnlineAsync(Ct));
        Assert.True(Service.IsLicensed);

        _app.Time.Now += TimeSpan.FromSeconds(1);
        Service.Refresh();
        Assert.Equal(LicenseStatus.CheckOverdue, Service.Current.Status);
        Assert.False(Service.IsEnabled(TestFeature.Reports));

        _server.IsReachable = true;
        Assert.Equal(LicenseCheckOutcome.Confirmed, await Service.CheckOnlineAsync(Ct));
        Assert.True(Service.IsLicensed);
        Assert.Null(Service.LastCheckError);
        Assert.Equal(_app.Time.Now, Service.LastConfirmedUtc);
    }

    /// <summary>
    /// A revoked license stops at the next check and stays stopped after a restart without a network.
    /// </summary>
    [Fact]
    public async Task A_revoked_license_stops_and_stays_stopped_offline()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);

        _server.Verdict = LicenseCheckVerdict.Revoked;
        Assert.Equal(LicenseCheckOutcome.Rejected, await Service.CheckOnlineAsync(Ct));
        Assert.Equal(LicenseStatus.Revoked, Service.Current.Status);

        _server.IsReachable = false;
        _app.Restart();
        Assert.Equal(LicenseStatus.Revoked, Service.Current.Status);
        Assert.False(Service.IsEnabled(TestFeature.Reports));
    }

    /// <summary>
    /// A revocation that can't be saved holds while the app runs, and is saved as soon as that works again.
    /// </summary>
    [Fact]
    public async Task A_revocation_that_cannot_be_saved_is_not_forgotten()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _app.Store.FailSaves = true;
        _server.Verdict = LicenseCheckVerdict.Revoked;
        await Service.CheckOnlineAsync(Ct);
        _server.IsReachable = false;

        Service.Refresh();
        Assert.Equal(LicenseStatus.Revoked, Service.Current.Status);

        _app.Store.FailSaves = false;
        Service.Refresh();
        _app.Restart();
        Assert.Equal(LicenseStatus.Revoked, Service.Current.Status);
    }

    /// <summary>
    /// A grace period whose start can't be saved doesn't start again at every refresh.
    /// </summary>
    [Fact]
    public void A_grace_period_that_cannot_be_saved_still_runs_out()
    {
        _app.Store.Stored = new StoredLicense(_app.Vendor.Issue(TestVendor.CreateLicense()), FakeTime.Start, FakeTime.Start);
        _app.Store.FailSaves = true;
        _app.Restart();
        Assert.True(Service.IsLicensed);

        _app.Time.Now = FakeTime.Start.AddDays(15);
        Service.Refresh();

        Assert.Equal(LicenseStatus.CheckOverdue, Service.Current.Status);
    }

    /// <summary>
    /// A key that another instance of the app stored in the meantime wins over state that couldn't be saved.
    /// </summary>
    [Fact]
    public async Task A_key_stored_by_another_instance_replaces_unsaved_state()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _app.Store.FailSaves = true;
        _server.Verdict = LicenseCheckVerdict.Revoked;
        await Service.CheckOnlineAsync(Ct);

        var other = new StoredLicense(_app.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Analytics)), FakeTime.Start, FakeTime.Start, FakeTime.Start);
        _app.Store.Stored = other;
        _app.Store.FailSaves = false;
        Service.Refresh();

        Assert.True(Service.IsEnabled(TestFeature.Analytics));
        Assert.Equal(other, _app.Store.Stored);
    }

    /// <summary>
    /// Removing a revoked key and entering it again without a network doesn't bring it back.
    /// </summary>
    [Fact]
    public async Task Entering_a_revoked_key_again_offline_is_refused()
    {
        var key = _app.Vendor.Issue(TestVendor.CreateLicense());
        await Service.ActivateAsync(key, Ct);
        _server.Verdict = LicenseCheckVerdict.Revoked;
        await Service.CheckOnlineAsync(Ct);
        _server.IsReachable = false;

        Service.Deactivate();

        Assert.Equal(LicenseStatus.Revoked, (await Service.ActivateAsync(key, Ct)).Status);
        Assert.Equal(LicenseStatus.Revoked, Service.Activate(key).Status);
        Assert.False(Service.IsLicensed);
    }

    /// <summary>
    /// The verdict is also remembered while another license is active in between.
    /// </summary>
    [Fact]
    public async Task A_revocation_is_remembered_while_another_key_is_active()
    {
        var revoked = _app.Vendor.Issue(TestVendor.CreateLicense());
        await Service.ActivateAsync(revoked, Ct);
        _server.Verdict = LicenseCheckVerdict.Revoked;
        await Service.CheckOnlineAsync(Ct);
        _server.Verdict = LicenseCheckVerdict.Valid;
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _server.IsReachable = false;

        Assert.Equal(LicenseStatus.Revoked, (await Service.ActivateAsync(revoked, Ct)).Status);
        Assert.True(Service.IsLicensed); // the other one is still active
    }

    /// <summary>
    /// A license revoked by mistake works again once the server says so.
    /// </summary>
    [Fact]
    public async Task A_reinstated_license_works_again()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _server.Verdict = LicenseCheckVerdict.Revoked;
        await Service.CheckOnlineAsync(Ct);
        Assert.True(Service.IsCheckDue());

        _server.Verdict = LicenseCheckVerdict.Valid;

        Assert.Equal(LicenseCheckOutcome.Confirmed, await Service.CheckOnlineAsync(Ct));
        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// Removing a key and entering it again doesn't restart the grace period.
    /// </summary>
    [Fact]
    public async Task Entering_a_key_again_does_not_restart_the_grace_period()
    {
        var key = _app.Vendor.Issue(TestVendor.CreateLicense());
        _server.IsReachable = false;
        await Service.ActivateAsync(key, Ct);
        _app.Time.Now = FakeTime.Start.AddDays(10);
        Service.Deactivate();
        Assert.True((await Service.ActivateAsync(key, Ct)).IsValid);

        _app.Time.Now = FakeTime.Start.AddDays(15);
        Service.Refresh();

        Assert.Equal(LicenseStatus.CheckOverdue, Service.Current.Status);
    }

    /// <summary>
    /// Setting the clock back can't stretch the grace period, even for a license that never expires.
    /// </summary>
    [Fact]
    public async Task Setting_the_clock_back_does_not_stretch_the_grace_period()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _app.Time.Now = FakeTime.Start.AddDays(13);
        Service.Refresh();

        _app.Time.Now = FakeTime.Start.AddDays(1);
        Service.Refresh();

        Assert.Equal(LicenseStatus.ClockTampered, Service.Current.Status);
    }

    /// <summary>
    /// A clock that was ahead by mistake is forgiven once the server vouches for the time.
    /// </summary>
    [Fact]
    public async Task A_corrected_clock_is_forgiven_by_the_server()
    {
        _app.Time.Now = FakeTime.Start.AddDays(100);
        _server.IsReachable = false;
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        _app.Time.Now = FakeTime.Start;
        Service.Refresh();
        Assert.Equal(LicenseStatus.ClockTampered, Service.Current.Status);

        _server.IsReachable = true;
        await Service.CheckOnlineAsync(Ct);

        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// A check made while the clock is ahead doesn't extend the grace period once the clock is set back.
    /// </summary>
    [Fact]
    public async Task A_check_with_the_clock_ahead_does_not_stretch_the_grace_period()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        await CheckWithClockAheadAsync(TimeSpan.FromDays(300));
        Assert.True(Service.IsLicensed); // a clock that is wrong but steady does no harm

        _server.IsReachable = false;
        _app.Time.Now = FakeTime.Start.AddMinutes(5);
        Service.Refresh();

        Assert.Equal(LicenseStatus.CheckOverdue, Service.Current.Status);
        Assert.True(Service.IsCheckDue());

        _app.Restart();
        Assert.Equal(LicenseStatus.CheckOverdue, Service.Current.Status);
    }

    /// <summary>
    /// A customer who corrects a clock that was ahead gets the license back at the next check.
    /// </summary>
    [Fact]
    public async Task A_check_after_correcting_the_clock_restores_the_license()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        await CheckWithClockAheadAsync(TimeSpan.FromDays(300));
        _app.Time.Now = FakeTime.Start.AddMinutes(5);
        _server.Answer = null;

        Assert.Equal(LicenseCheckOutcome.Confirmed, await Service.CheckOnlineAsync(Ct));

        Assert.True(Service.IsLicensed);
        Assert.Equal(_app.Time.Now, Service.LastConfirmedUtc);
    }

    /// <summary>
    /// A clock that was only slightly ahead is within the tolerance, so correcting it changes nothing.
    /// </summary>
    [Fact]
    public async Task A_clock_slightly_ahead_during_a_check_is_tolerated()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        await CheckWithClockAheadAsync(TimeSpan.FromHours(36));

        _app.Time.Now = FakeTime.Start;
        Service.Refresh();

        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// Sets this machine's clock ahead and confirms the license with a server whose clock is right.
    /// </summary>
    private async Task CheckWithClockAheadAsync(TimeSpan ahead)
    {
        _server.Answer = request => LicenseCheckSigning.Sign(
            new LicenseCheckAnswer(request.ProductId, request.LicenseId, LicenseCheckVerdict.Valid, request.Nonce, FakeTime.Start, request.MachineId),
            TestVendor.KeyId, _app.Vendor.SigningKey);
        _app.Time.Now = FakeTime.Start + ahead;
        Assert.Equal(LicenseCheckOutcome.Confirmed, await Service.CheckOnlineAsync(Ct));
    }

    /// <summary>
    /// A fake server that answers "valid" without the product's signing key is not believed.
    /// </summary>
    [Fact]
    public async Task An_answer_from_a_fake_server_is_not_believed()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        using var attacker = SigningKeyUtil.Generate();
        _server.Answer = request => LicenseCheckSigning.Sign(
            new LicenseCheckAnswer(request.ProductId, request.LicenseId, LicenseCheckVerdict.Valid, request.Nonce, _app.Time.Now, request.MachineId),
            TestVendor.KeyId, attacker);
        _app.Time.Now = FakeTime.Start.AddDays(2);

        Assert.Equal(LicenseCheckOutcome.Failed, await Service.CheckOnlineAsync(Ct));
        Assert.Equal(FakeTime.Start, Service.LastConfirmedUtc);
    }

    /// <summary>
    /// A recorded "valid" answer can't be played back later.
    /// </summary>
    [Fact]
    public async Task A_replayed_answer_is_not_believed()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);
        var recorded = _server.Sign(_server.LastRequest!);
        _server.Answer = _ => recorded;

        Assert.Equal(LicenseCheckOutcome.Failed, await Service.CheckOnlineAsync(Ct));
    }

    /// <summary>
    /// An offline-only license is never sent to the server and needs no confirmation.
    /// </summary>
    [Fact]
    public async Task An_offline_only_license_is_never_checked()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense() with { Flags = LicenseFlags.OfflineOnly }), Ct);
        _app.Time.Now = FakeTime.Start.AddYears(1);
        Service.Refresh();

        Assert.True(Service.IsLicensed);
        Assert.False(Service.ChecksOnline);
        Assert.False(Service.IsCheckDue());
        Assert.Equal(LicenseCheckOutcome.NotNeeded, await Service.CheckOnlineAsync(Ct));
        Assert.Equal(0, _server.Calls);
    }

    /// <summary>
    /// A check is due once the interval has passed since the last confirmation.
    /// </summary>
    [Fact]
    public async Task A_check_is_due_after_the_interval()
    {
        Assert.False(Service.IsCheckDue()); // nothing to check yet
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);

        _app.Time.Now = FakeTime.Start.AddDays(1).AddSeconds(-1);
        Assert.False(Service.IsCheckDue());

        _app.Time.Now = FakeTime.Start.AddDays(1);
        Assert.True(Service.IsCheckDue());
    }

    /// <summary>
    /// After a wrong clock is corrected a check is due at once: the server can vouch for the time.
    /// </summary>
    [Fact]
    public async Task A_check_is_due_when_the_clock_looks_set_back()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))), Ct);
        _app.Time.Now = FakeTime.Start.AddYears(5);
        Service.Refresh();
        Assert.Equal(LicenseStatus.Expired, Service.Current.Status);

        _app.Time.Now = FakeTime.Start.AddHours(2);
        Service.Refresh();
        Assert.Equal(LicenseStatus.ClockTampered, Service.Current.Status);
        Assert.True(Service.IsCheckDue());

        await Service.CheckOnlineAsync(Ct);
        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// When the app shuts down during a check, that isn't recorded as a failure.
    /// </summary>
    [Fact]
    public async Task Cancelling_a_check_is_not_a_failure()
    {
        await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense()), Ct);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.CheckOnlineAsync(new CancellationToken(canceled: true)));

        Assert.Null(Service.LastCheckError);
        Assert.True(Service.IsLicensed);
    }
}
