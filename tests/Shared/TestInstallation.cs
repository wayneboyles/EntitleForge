using EntitleForge.Hosting;
using EntitleForge.Hosting.Checks;
using EntitleForge.Products;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EntitleForge.Testing;

/// <summary>
/// One installation of the product: a vendor, a clock and a store, and the license service that runs on them.
/// </summary>
internal sealed class TestInstallation : IDisposable
{
    private readonly LicensedProduct _product;
    private readonly ILicenseCheckClient? _checkClient;

    /// <summary>
    /// Installs the product without a license.
    /// </summary>
    /// <param name="onlineCheck">The online check settings, or null for offline only.</param>
    /// <param name="createCheckClient">Creates the license server's stand-in. Needed with <paramref name="onlineCheck"/>.</param>
    public TestInstallation(OnlineLicenseCheck? onlineCheck = null, Func<TestVendor, FakeTime, ILicenseCheckClient>? createCheckClient = null)
    {
        _product = Vendor.CreateProduct(onlineCheck);
        _checkClient = createCheckClient?.Invoke(Vendor, Time);
        Service = Start();
    }

    /// <summary>
    /// Issues the keys.
    /// </summary>
    public TestVendor Vendor { get; } = new();

    /// <summary>
    /// The installation's clock.
    /// </summary>
    public FakeTime Time { get; } = new();

    /// <summary>
    /// The installation's license store.
    /// </summary>
    public MemoryLicenseStore Store { get; } = new();

    /// <summary>
    /// The running service.
    /// </summary>
    public LicenseService Service { get; private set; }

    /// <summary>
    /// Starts the app again: a new service on the same store.
    /// </summary>
    public void Restart() => Service = Start();

    /// <summary>
    /// Disposes the vendor's signing key.
    /// </summary>
    public void Dispose() => Vendor.Dispose();

    private LicenseService Start() =>
        new(_product, Store, _product.CreateValidator(), Time, Options.Create(new LicensingOptions()), NullLogger<LicenseService>.Instance, _checkClient);
}
