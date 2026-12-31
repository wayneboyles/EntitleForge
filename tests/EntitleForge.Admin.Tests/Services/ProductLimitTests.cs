using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Services;
using EntitleForge.Products;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Services;

/// <summary>
/// Tests for a product's limits: saving them, their values per edition, and what <see cref="ClientCodeGenerator"/> makes of them.
/// </summary>
public sealed class ProductLimitTests : IAsyncLifetime
{
    private const ushort ProductId = 1;

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ServiceProvider _services = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ProductService Products => _services.GetRequiredService<ProductService>();

    /// <summary>
    /// Creates a database with a product.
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
            .BuildServiceProvider();

        await using var db = await _services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync(Ct);
        await db.Database.MigrateAsync(Ct);
        db.Add(new Product { Id = ProductId, Name = "Acme Ops", Code = "acme-ops", ClientNamespace = "AcmeOps.Licensing" });
        await db.SaveChangesAsync(Ct);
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
    /// The generated file has the default, and only the values editions set themselves.
    /// </summary>
    [Fact]
    public async Task The_generated_file_has_the_values_of_each_edition()
    {
        var checks = await Products.AddLimitAsync(ProductId, "MaxChecks", "", null, 10);
        await SaveEditionAsync("Standard");
        await SaveEditionAsync("Pro", (checks.Id, 50));
        await SaveEditionAsync("Enterprise", (checks.Id, LicensedLimit.Unlimited));

        var code = await GenerateAsync();

        Assert.Contains("public enum Limit : byte", code);
        Assert.Contains("    MaxChecks = 1,", code);
        Assert.Contains("new(Limit.MaxChecks, \"Max Checks\", 10, \"\")", code);
        Assert.DoesNotContain("// Standard", code);
        Assert.Contains("[2] = 50, // Pro", code);
        Assert.Contains("[3] = LicensedLimit.Unlimited, // Enterprise", code);
    }

    /// <summary>
    /// Without limits the file doesn't mention them, so it still compiles against older versions of the library.
    /// </summary>
    [Fact]
    public async Task The_generated_file_is_unchanged_without_limits()
    {
        await SaveEditionAsync("Standard");

        Assert.DoesNotContain("Limit", await GenerateAsync());
    }

    /// <summary>
    /// A retired limit stays in the file with its values, so apps that still read it keep working. Its id isn't used again.
    /// </summary>
    [Fact]
    public async Task A_retired_limit_keeps_its_id_and_values()
    {
        var checks = await Products.AddLimitAsync(ProductId, "MaxChecks", "", null, 10);
        await SaveEditionAsync("Pro", (checks.Id, 50));
        await Products.UpdateLimitAsync(ProductId, checks.Id, checks.Name, null, 10, retired: true);

        var users = await Products.AddLimitAsync(ProductId, "MaxUsers", "", null, 5);
        var code = await GenerateAsync();

        Assert.Equal(2, users.Id);
        Assert.Contains("[Obsolete(\"This limit has been retired in EntitleForge.\")]\n    MaxChecks = 1,", code);
        Assert.Contains("[1] = 50, // Pro", code);
    }

    /// <summary>
    /// Saving an edition again changes, adds and removes its values.
    /// </summary>
    [Fact]
    public async Task Saving_an_edition_replaces_its_values()
    {
        var checks = await Products.AddLimitAsync(ProductId, "MaxChecks", "", null, 10);
        var users = await Products.AddLimitAsync(ProductId, "MaxUsers", "", null, 5);
        var sites = await Products.AddLimitAsync(ProductId, "MaxSites", "", null, 1);
        var pro = await SaveEditionAsync("Pro", (checks.Id, 50), (users.Id, 20));

        await SaveEditionAsync(pro.Code, "Pro", (checks.Id, 60), (sites.Id, 0));

        var product = await Products.GetAsync(ProductId);
        Assert.Equal("Max Checks: 60, Max Users: 5, Max Sites: 0", ProductService.DescribeLimits(product!.Editions.Single(), product.Limits));
    }

    /// <summary>
    /// Bad keys and values are refused.
    /// </summary>
    [Fact]
    public async Task Invalid_limits_are_refused()
    {
        var checks = await Products.AddLimitAsync(ProductId, "MaxChecks", "", null, 10);

        await Assert.ThrowsAsync<ArgumentException>(() => Products.AddLimitAsync(ProductId, "MaxChecks", "", null, 10));
        await Assert.ThrowsAsync<ArgumentException>(() => Products.AddLimitAsync(ProductId, "max checks", "", null, 10));
        await Assert.ThrowsAsync<ArgumentException>(() => Products.AddLimitAsync(ProductId, "MaxUsers", "", null, -1));
        await Assert.ThrowsAsync<ArgumentException>(() => SaveEditionAsync("Pro", (checks.Id, -1)));
        await Assert.ThrowsAsync<ArgumentException>(() => SaveEditionAsync("Pro", (99, 1)));
    }

    /// <summary>
    /// Staff enter whole numbers or "unlimited". Separators are refused, because their meaning depends on the country.
    /// </summary>
    /// <param name="text">What is entered.</param>
    /// <param name="expected">The value, or null for "use the default".</param>
    [Theory]
    [InlineData("", null)]
    [InlineData(" 50 ", 50L)]
    [InlineData("0", 0L)]
    [InlineData("Unlimited", LicensedLimit.Unlimited)]
    public void Values_are_read(string text, long? expected) => Assert.Equal(expected, LimitValue.Parse(text));

    /// <summary>
    /// Anything else is refused.
    /// </summary>
    /// <param name="text">What is entered.</param>
    [Theory]
    [InlineData("-1")]
    [InlineData("1,000")]
    [InlineData("1.5")]
    [InlineData("many")]
    [InlineData("99999999999999999999")]
    public void Other_values_are_refused(string text) => Assert.Throws<ArgumentException>(() => LimitValue.Parse(text));

    private Task<ProductEdition> SaveEditionAsync(string name, params (byte Id, long Value)[] limits) => SaveEditionAsync(0, name, limits);

    private Task<ProductEdition> SaveEditionAsync(byte code, string name, params (byte Id, long Value)[] limits) => Products.SaveEditionAsync(new ProductEdition
    {
        ProductId = ProductId,
        Code = code,
        Name = name,
        IncludesAllFeatures = true,
        Limits = [.. limits.Select(l => new ProductEditionLimit { LimitId = l.Id, Value = l.Value })],
    });

    private async Task<string> GenerateAsync() => ClientCodeGenerator.Generate((await Products.GetAsync(ProductId))!);
}
