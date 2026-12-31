using EntitleForge.Hosting;
using EntitleForge.Hosting.Storage;
using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Products;
using EntitleForge.Testing;
using EntitleForge.Validation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EntitleForge.Tests.Hosting;

/// <summary>
/// Tests for <see cref="LicenseService"/> in a product that only checks offline.
/// </summary>
public sealed class LicenseServiceTests : IDisposable
{
    private readonly TestInstallation _app = new();

    private LicenseService Service => _app.Service;

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _app.Dispose();

    /// <summary>
    /// Without a license, nothing is enabled except "no feature".
    /// </summary>
    [Fact]
    public void Without_a_key_no_feature_is_enabled()
    {
        Assert.Equal(LicenseStatus.NotActivated, Service.Current.Status);
        Assert.False(Service.IsLicensed);
        Assert.Null(Service.ActivatedUtc);
        Assert.False(Service.IsEnabled(TestFeature.Reports));
        Assert.False(Service.IsAnyEnabled(LicenseData.AllFeatures));
        Assert.True(Service.IsEnabled(TestFeature.None));
    }

    /// <summary>
    /// A valid key enables exactly its features and is stored in its canonical form.
    /// </summary>
    [Fact]
    public async Task Activating_a_valid_key_enables_its_features()
    {
        var key = _app.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports));

        var result = await Service.ActivateAsync($" {key.ToLowerInvariant()} ", TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        Assert.True(Service.IsLicensed);
        Assert.Equal(FakeTime.Start, Service.ActivatedUtc);
        Assert.Equal(key, _app.Store.Stored!.Key);
        Assert.True(Service.IsEnabled(TestFeature.Reports));
        Assert.False(Service.IsEnabled(TestFeature.Reports | TestFeature.Analytics));
        Assert.True(Service.IsAnyEnabled((ulong)(TestFeature.Reports | TestFeature.Analytics)));
    }

    /// <summary>
    /// A limit follows the license's edition, falls back to its default, and is 0 without a license.
    /// </summary>
    [Fact]
    public void GetLimit_follows_the_edition()
    {
        Assert.Equal(0, Service.GetLimit(TestLimit.MaxChecks));

        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense() with { Edition = 1 }));
        Assert.Equal(10, Service.GetLimit(TestLimit.MaxChecks));

        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense() with { Edition = 2 }));
        Assert.Equal(50, Service.GetLimit(TestLimit.MaxChecks));
        Assert.Equal(5, Service.GetLimit(TestLimit.MaxUsers));

        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense() with { Edition = 3 }));
        Assert.Equal(LicensedLimit.Unlimited, Service.GetLimit(TestLimit.MaxChecks));

        // An edition added after this build shipped.
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense() with { Edition = 9 }));
        Assert.Equal(10, Service.GetLimit(TestLimit.MaxChecks));
    }

    /// <summary>
    /// An expired license allows nothing, although its details can still be shown.
    /// </summary>
    [Fact]
    public void GetLimit_is_0_after_the_license_expires()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(1)) with { Edition = 2 }));
        Assert.Equal(50, Service.GetLimit(TestLimit.MaxChecks));

        _app.Time.Now = FakeTime.Start.AddDays(2);
        Service.Refresh();

        Assert.NotNull(Service.Current.License);
        Assert.Equal(0, Service.GetLimit(TestLimit.MaxChecks));
    }

    /// <summary>
    /// A value that isn't one of the product's limits is a mistake in the app, with or without a license.
    /// </summary>
    [Fact]
    public void GetLimit_refuses_an_unknown_limit()
    {
        Assert.Throws<ArgumentException>(() => Service.GetLimit((TestLimit)99));
        Assert.Throws<ArgumentException>(() => Service.GetLimit(TestFeature.Reports));
    }

    /// <summary>
    /// A bad key leaves the active license alone.
    /// </summary>
    [Fact]
    public async Task Activating_a_bad_key_keeps_the_current_license()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense()));
        var stored = _app.Store.Stored;

        var result = await Service.ActivateAsync(_app.Vendor.Issue(TestVendor.CreateLicense() with { ProductId = 43 }), TestContext.Current.CancellationToken);

        Assert.Equal(LicenseStatus.WrongProduct, result.Status);
        Assert.True(Service.IsLicensed);
        Assert.Same(stored, _app.Store.Stored);
    }

    /// <summary>
    /// A new key replaces the old one, with its own features.
    /// </summary>
    [Fact]
    public void Activating_another_key_replaces_the_license()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports)));
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Analytics)));

        Assert.False(Service.IsEnabled(TestFeature.Reports));
        Assert.True(Service.IsEnabled(TestFeature.Analytics));
    }

    /// <summary>
    /// The license is still active after a restart.
    /// </summary>
    [Fact]
    public void A_license_survives_a_restart()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense()));

        _app.Restart();

        Assert.True(Service.IsEnabled(TestFeature.Reports));
    }

    /// <summary>
    /// A stored key that was edited is refused at startup.
    /// </summary>
    [Fact]
    public void An_edited_license_store_is_refused()
    {
        using var other = new TestVendor();
        _app.Store.Stored = new StoredLicense(other.Issue(TestVendor.CreateLicense()), FakeTime.Start, FakeTime.Start);

        _app.Restart();

        Assert.Equal(LicenseStatus.InvalidSignature, Service.Current.Status);
        Assert.False(Service.IsEnabled(TestFeature.Reports));
    }

    /// <summary>
    /// A machine-bound key works here only when it was made for this computer.
    /// </summary>
    [Fact]
    public void A_machine_bound_key_must_be_for_this_machine()
    {
        var license = TestVendor.CreateLicense();
        var other = MachineId.FromBytes(new byte[MachineId.Length]);

        Assert.Equal(LicenseStatus.WrongMachine, Service.Activate(_app.Vendor.Issue(license with { MachineId = other })).Status);
        Assert.Equal(LicenseStatus.Valid, Service.Activate(_app.Vendor.Issue(license with { MachineId = Service.Machine.Id })).Status);
        Assert.Equal(TestVendor.ThisMachine, Service.Machine.Id);
    }

    /// <summary>
    /// An expiry takes effect at the next refresh, without a restart.
    /// </summary>
    [Fact]
    public void An_expired_license_stops_at_the_next_refresh()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))));
        var changes = CountChanges();

        _app.Time.Now = FakeTime.Start.AddDays(29);
        Service.Refresh();
        Assert.True(Service.IsEnabled(TestFeature.Reports));
        Assert.Equal(0, changes());

        _app.Time.Now = FakeTime.Start.AddDays(30);
        Service.Refresh();
        Assert.Equal(LicenseStatus.Expired, Service.Current.Status);
        Assert.False(Service.IsEnabled(TestFeature.Reports));
        Assert.Equal(1, changes());
    }

    /// <summary>
    /// Setting the clock back can't extend an expiring license. A small correction is tolerated.
    /// </summary>
    /// <param name="hoursBack">How far the clock goes back.</param>
    /// <param name="expected">The resulting status.</param>
    [Theory]
    [InlineData(36, LicenseStatus.Valid)]
    [InlineData(37, LicenseStatus.ClockTampered)]
    public void Setting_the_clock_back_stops_an_expiring_license(int hoursBack, LicenseStatus expected)
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))));
        _app.Time.Now = FakeTime.Start.AddDays(20);
        Service.Refresh();

        _app.Time.Now -= TimeSpan.FromHours(hoursBack);
        _app.Restart();

        Assert.Equal(expected, Service.Current.Status);
    }

    /// <summary>
    /// The time is still recorded after a license expired, so setting the clock back doesn't revive it.
    /// </summary>
    [Fact]
    public void Setting_the_clock_back_does_not_revive_an_expired_license()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))));
        _app.Time.Now = FakeTime.Start.AddDays(60);
        _app.Restart();
        Assert.Equal(LicenseStatus.Expired, Service.Current.Status);

        _app.Time.Now = FakeTime.Start.AddDays(1);
        _app.Restart();

        Assert.Equal(LicenseStatus.ClockTampered, Service.Current.Status);
    }

    /// <summary>
    /// After the clock was ahead by mistake and has been corrected, a newly issued key gets the customer going again.
    /// </summary>
    [Fact]
    public void A_newly_issued_key_recovers_from_a_clock_that_was_ahead()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))));
        _app.Time.Now = FakeTime.Start.AddYears(5);
        Service.Refresh();
        _app.Time.Now = FakeTime.Start.AddDays(2);
        Service.Refresh();
        Assert.Equal(LicenseStatus.ClockTampered, Service.Current.Status);

        var renewed = TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30)) with { IssuedUtc = FakeTime.Start.AddDays(2) };

        Assert.Equal(LicenseStatus.Valid, Service.Activate(_app.Vendor.Issue(renewed)).Status);
        _app.Restart();
        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// Only a key that is new here and issued later resets the clock check: not the same key, one that isn't newer, or
    /// one used before.
    /// </summary>
    [Fact]
    public void An_earlier_key_does_not_reset_the_clock_check()
    {
        var perpetual = _app.Vendor.Issue(TestVendor.CreateLicense());
        var sameDate = _app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30)));
        var newer = _app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30)) with { IssuedUtc = FakeTime.Start.AddDays(1) });
        _app.Time.Now = FakeTime.Start.AddDays(2);
        Assert.True(Service.Activate(newer).IsValid);
        _app.Time.Now = FakeTime.Start.AddDays(60);
        Service.Refresh();
        _app.Time.Now = FakeTime.Start.AddDays(2);

        Assert.Equal(LicenseStatus.ClockTampered, Service.Activate(newer).Status);
        Assert.Equal(LicenseStatus.ClockTampered, Service.Activate(sameDate).Status);

        // A perpetual key doesn't depend on the clock, but must not be a way to use the expired one again.
        Assert.True(Service.Activate(perpetual).IsValid);
        Assert.Equal(LicenseStatus.ClockTampered, Service.Activate(newer).Status);
    }

    /// <summary>
    /// The clock doesn't matter for a license that never expires.
    /// </summary>
    [Fact]
    public void Setting_the_clock_back_does_not_affect_a_perpetual_license()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense()));

        _app.Time.Now = FakeTime.Start.AddYears(-1);
        Service.Refresh();

        Assert.True(Service.IsLicensed);
    }

    /// <summary>
    /// The clock can't be earlier than the date the key was issued, even on a fresh installation.
    /// </summary>
    [Fact]
    public void A_clock_before_the_issue_date_is_noticed()
    {
        _app.Time.Now = FakeTime.Start.AddDays(-10);

        var result = Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30))));

        Assert.Equal(LicenseStatus.ClockTampered, result.Status);
        Assert.Null(_app.Store.Stored);
    }

    /// <summary>
    /// Removing a license stops it, also after a restart.
    /// </summary>
    [Fact]
    public void Deactivating_removes_the_license()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense()));

        Service.Deactivate();
        Assert.Equal(LicenseStatus.NotActivated, Service.Current.Status);
        Assert.Null(Service.ActivatedUtc);

        _app.Restart();
        Assert.Equal(LicenseStatus.NotActivated, Service.Current.Status);
    }

    /// <summary>
    /// Removing a key, setting the clock back and entering it again doesn't get around the clock check.
    /// </summary>
    [Fact]
    public void Deactivating_does_not_reset_the_clock_check()
    {
        var key = _app.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(30)));
        Service.Activate(key);
        _app.Time.Now = FakeTime.Start.AddDays(40);
        Service.Deactivate();

        _app.Time.Now = FakeTime.Start.AddDays(1);

        Assert.Equal(LicenseStatus.ClockTampered, Service.Activate(key).Status);
    }

    /// <summary>
    /// The exception carries the feature's bits and name.
    /// </summary>
    [Fact]
    public void EnsureEnabled_throws_for_an_unlicensed_feature()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports)));

        Service.EnsureEnabled(TestFeature.Reports);
        var error = Assert.Throws<FeatureNotLicensedException>(() => Service.EnsureEnabled(TestFeature.Export));

        Assert.Equal((ulong)TestFeature.Export, error.Feature);
        Assert.Contains("Data Export", error.Message);
    }

    /// <summary>
    /// A subscriber that throws doesn't fail the activation or stop the other subscribers.
    /// </summary>
    [Fact]
    public void A_failing_subscriber_does_not_stop_the_others()
    {
        Service.Changed += () => throw new InvalidOperationException("Broken subscriber");
        var changes = CountChanges();

        Assert.True(Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense())).IsValid);
        Service.Deactivate();

        Assert.Equal(2, changes());
    }

    /// <summary>
    /// A product without online checks never needs the server.
    /// </summary>
    [Fact]
    public async Task Online_checks_are_not_needed()
    {
        Service.Activate(_app.Vendor.Issue(TestVendor.CreateLicense()));

        Assert.False(Service.ChecksOnline);
        Assert.False(Service.IsCheckDue());
        Assert.Null(Service.ConfirmBeforeUtc);
        Assert.Equal(LicenseCheckOutcome.NotNeeded, await Service.CheckOnlineAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// A wrong combination of dependencies is noticed at startup.
    /// </summary>
    [Fact]
    public void The_constructor_refuses_a_wrong_setup()
    {
        var product = _app.Vendor.CreateProduct();
        var online = _app.Vendor.CreateProduct(new OnlineLicenseCheck { ServerUrl = new Uri("https://licensing.example.com/") });
        var otherValidator = new LicenseValidator(43, product.TrustedKeys);

        Assert.Throws<InvalidOperationException>(() => Create(product, otherValidator));
        Assert.Throws<InvalidOperationException>(() => Create(online, online.CreateValidator()));
    }

    private LicenseService Create(LicensedProduct product, LicenseValidator validator) =>
        new(product, _app.Store, validator, _app.Time, Options.Create(new LicensingOptions()), NullLogger<LicenseService>.Instance);

    private Func<int> CountChanges()
    {
        var count = 0;
        Service.Changed += () => count++;
        return () => count;
    }
}
