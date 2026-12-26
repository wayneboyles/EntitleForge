using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Services;
using EntitleForge.Keys;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Services;

/// <summary>
/// Tests for the features <see cref="LicenseIssuer"/> puts in a license after one of them is retired.
/// </summary>
public sealed class LicenseIssuerTests : IAsyncLifetime
{
    private const ushort ProductId = 1;

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ServiceProvider _services = null!;
    private int _customerId;
    private ProductFeature _reports = null!, _legacy = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LicenseIssuer Issuer => _services.GetRequiredService<LicenseIssuer>();

    private ProductService Products => _services.GetRequiredService<ProductService>();

    /// <summary>
    /// Creates a database with a customer, and a product with a signing key and two features.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync(Ct);
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>()
            .AddDbContextFactory<AdminDbContext>(o => o.UseSqlite(_connection))
            .AddSingleton<SigningKeyService>()
            .AddSingleton<ProductService>()
            .AddSingleton<LicenseIssuer>()
            .BuildServiceProvider();

        await using (var db = await _services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync(Ct))
        {
            await db.Database.MigrateAsync(Ct);
            var customer = new Customer { Name = "Customer" };
            db.AddRange(new Product { Id = ProductId, Name = "Acme Ops", Code = "acme-ops" }, customer);
            await db.SaveChangesAsync(Ct);
            _customerId = customer.Id;
        }

        await _services.GetRequiredService<SigningKeyService>().CreateAsync(ProductId, "Key");
        _reports = await Products.AddFeatureAsync(ProductId, "Reports", "Reports", null);
        _legacy = await Products.AddFeatureAsync(ProductId, "Legacy", "Legacy", null);
    }

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    /// <summary>
    /// An edition can still be issued after one of its features is retired, without that feature.
    /// </summary>
    [Fact]
    public async Task An_edition_is_issued_without_its_retired_feature()
    {
        var edition = await AddEditionAsync(_reports.Mask | _legacy.Mask);
        Assert.Equal(_reports.Mask | _legacy.Mask, (await IssueAsync(edition)).Features);

        await RetireLegacyAsync();
        var license = await IssueAsync(edition);

        Assert.Equal(_reports.Mask, license.Features);
        Assert.True(LicenseKeyCodec.TryDecode(license.Key, out var decoded));
        Assert.Equal(_reports.Mask, decoded!.License.Features);
    }

    /// <summary>
    /// An edition with every feature still carries every bit.
    /// </summary>
    [Fact]
    public async Task An_edition_with_all_features_is_unchanged()
    {
        var edition = await AddEditionAsync(0, includesAll: true);
        await RetireLegacyAsync();

        Assert.Equal(LicenseData.AllFeatures, (await IssueAsync(edition)).Features);
    }

    /// <summary>
    /// Asking for a retired feature by name is still refused.
    /// </summary>
    [Fact]
    public async Task A_retired_feature_cannot_be_chosen()
    {
        var edition = await AddEditionAsync(_reports.Mask);
        await RetireLegacyAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => IssueAsync(edition, _reports.Mask | _legacy.Mask));
    }

    /// <summary>
    /// An edition with nothing left to offer isn't issued as an empty license.
    /// </summary>
    [Fact]
    public async Task An_edition_with_only_retired_features_is_refused()
    {
        var edition = await AddEditionAsync(_legacy.Mask);
        await RetireLegacyAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => IssueAsync(edition));
    }

    private Task<ProductEdition> AddEditionAsync(ulong mask, bool includesAll = false) =>
        Products.SaveEditionAsync(new ProductEdition { ProductId = ProductId, Name = "Pro", FeatureMask = mask, IncludesAllFeatures = includesAll });

    private Task RetireLegacyAsync() => Products.UpdateFeatureAsync(ProductId, _legacy.Bit, "Legacy", null, retired: true);

    private Task<IssuedLicense> IssueAsync(ProductEdition edition, ulong? customFeatures = null) => Issuer.IssueAsync(
        new IssueLicenseRequest { ProductId = ProductId, CustomerId = _customerId, EditionCode = edition.Code, CustomFeatures = customFeatures }, "tester");
}
