using EntitleForge.Hosting;
using EntitleForge.Hosting.Checks;
using EntitleForge.Hosting.Storage;
using EntitleForge.Products;
using EntitleForge.Testing;
using EntitleForge.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EntitleForge.Tests.Hosting;

/// <summary>
/// Tests for <see cref="LicensingServiceCollectionExtensions"/>.
/// </summary>
public sealed class LicensingServiceCollectionExtensionsTests : IDisposable
{
    private readonly TestVendor _vendor = new();
    private readonly TemporaryFolder _folder = new();

    /// <summary>
    /// Deletes the license folder and disposes the signing key.
    /// </summary>
    public void Dispose()
    {
        _folder.Dispose();
        _vendor.Dispose();
    }

    /// <summary>
    /// The registered services activate a license, seal it on this machine for real, and find it again after a restart.
    /// </summary>
    [Fact]
    public void AddLicensing_registers_a_working_service()
    {
        var product = _vendor.CreateProduct();
        using (var first = Build(product))
        {
            var service = first.GetRequiredService<LicenseService>();
            Assert.Same(service, first.GetRequiredService<LicenseService>());
            Assert.True(service.Activate(_vendor.Issue(TestVendor.CreateLicense() with { IssuedUtc = DateTimeOffset.UnixEpoch.AddYears(50) })).IsValid);
            Assert.StartsWith(_folder.Path, service.StorageLocation);
        }

        using var second = Build(product);

        Assert.True(second.GetRequiredService<LicenseService>().IsEnabled(TestFeature.Reports));
    }

    /// <summary>
    /// The HTTP client for the license server is only there when the product checks online.
    /// </summary>
    [Fact]
    public void AddLicensing_adds_the_check_client_only_for_online_products()
    {
        using var offline = Build(_vendor.CreateProduct());
        using var online = Build(_vendor.CreateProduct(new OnlineLicenseCheck { ServerUrl = new Uri("https://licensing.example.com/") }));

        Assert.Null(offline.GetService<ILicenseCheckClient>());
        Assert.IsType<HttpLicenseCheckClient>(online.GetService<ILicenseCheckClient>());
        Assert.True(online.GetRequiredService<LicenseService>().ChecksOnline);
    }

    /// <summary>
    /// Settings come from the Licensing section; code runs after it and wins.
    /// </summary>
    [Fact]
    public void AddLicensing_reads_the_configuration_before_the_callback()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Licensing:RevalidateInterval"] = "00:10:00",
            ["Licensing:ClockSkewTolerance"] = "02:00:00",
            ["Licensing:LockedPageMode"] = "Upsell",
        }).Build();

        using var services = new ServiceCollection().AddLogging()
            .AddLicensing(_vendor.CreateProduct(), configuration, o => o.ClockSkewTolerance = TimeSpan.FromHours(5))
            .BuildServiceProvider();
        var options = services.GetRequiredService<IOptions<LicensingOptions>>().Value;

        Assert.Equal(TimeSpan.FromMinutes(10), options.RevalidateInterval);
        Assert.Equal(TimeSpan.FromHours(5), options.ClockSkewTolerance);
        Assert.Equal(LockedPageMode.Upsell, options.LockedPageMode);
    }

    /// <summary>
    /// Settings that would turn the re-check or the clock check off are refused.
    /// </summary>
    /// <param name="intervalSeconds">The re-check interval.</param>
    /// <param name="toleranceHours">The clock tolerance.</param>
    [Theory]
    [InlineData(0, 36)]
    [InlineData(86401, 36)]
    [InlineData(3600, -1)]
    [InlineData(3600, 721)]
    public void AddLicensing_refuses_settings_out_of_range(int intervalSeconds, int toleranceHours)
    {
        using var services = Build(_vendor.CreateProduct(), o =>
        {
            o.RevalidateInterval = TimeSpan.FromSeconds(intervalSeconds);
            o.ClockSkewTolerance = TimeSpan.FromHours(toleranceHours);
        });

        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<LicensingOptions>>().Value);
    }

    /// <summary>
    /// A product definition that could never accept a key fails at registration.
    /// </summary>
    [Fact]
    public void AddLicensing_refuses_an_unusable_product()
    {
        var product = new LicensedProduct { ProductId = 1, Name = "Acme", Code = "acme", TrustedKeys = new Dictionary<byte, byte[]>() };

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddLicensing(product));
    }

    private ServiceProvider Build(LicensedProduct product, Action<LicensingOptions>? configure = null) =>
        new ServiceCollection().AddLogging()
            .AddLicensing(product, configure: o =>
            {
                o.StoragePath = _folder.Path;
                configure?.Invoke(o);
            })
            .BuildServiceProvider();
}
