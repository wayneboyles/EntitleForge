using System.Security.Cryptography;
using EntitleForge.Keys;
using EntitleForge.Products;
using EntitleForge.Signing;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Products;

/// <summary>
/// Tests for <see cref="LicensedProduct"/>.
/// </summary>
public sealed class LicensedProductTests : IDisposable
{
    private readonly TestVendor _vendor = new();

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _vendor.Dispose();

    /// <summary>
    /// A complete definition passes, with and without online checks.
    /// </summary>
    [Fact]
    public void Validate_accepts_a_complete_product()
    {
        _vendor.CreateProduct().Validate();
        _vendor.CreateProduct(new OnlineLicenseCheck { ServerUrl = new Uri("https://licensing.example.com/") }).Validate();
    }

    /// <summary>
    /// Product codes allow lowercase letters, digits, dots and hyphens. The code names a folder, so nothing else gets through.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="isValid">Whether it is accepted.</param>
    [Theory]
    [InlineData("acme", true)]
    [InlineData("acme-ops.2", true)]
    [InlineData("", false)]
    [InlineData("Acme", false)]
    [InlineData("-acme", false)]
    [InlineData("acme ops", false)]
    [InlineData("..", false)]
    [InlineData("../acme", false)]
    [InlineData("acme\\ops", false)]
    [InlineData("acme\n", false)]
    public void Validate_checks_the_code(string code, bool isValid)
    {
        AssertValidity(isValid, Product(code: code));
    }

    /// <summary>
    /// The product needs an id and a name.
    /// </summary>
    [Fact]
    public void Validate_requires_an_id_and_a_name()
    {
        AssertValidity(false, Product(productId: 0));
        AssertValidity(false, Product(name: " "));
    }

    /// <summary>
    /// A product that trusts no key could never be licensed.
    /// </summary>
    [Fact]
    public void Validate_requires_a_trusted_key()
    {
        AssertValidity(false, Product(trustedKeys: new Dictionary<byte, byte[]>()));
    }

    /// <summary>
    /// A private key pasted into the app is caught at startup, before it ships.
    /// </summary>
    [Fact]
    public void Validate_refuses_a_private_key()
    {
        AssertValidity(false, ProductTrusting(SigningKeyUtil.ExportPrivate(_vendor.SigningKey)));
    }

    /// <summary>
    /// Damaged keys and keys of another size are refused.
    /// </summary>
    [Fact]
    public void Validate_refuses_a_key_that_is_not_a_p256_public_key()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var publicKey = SigningKeyUtil.ExportPublic(_vendor.SigningKey);

        AssertValidity(false, ProductTrusting(SigningKeyUtil.ExportPublic(p384)));
        AssertValidity(false, ProductTrusting(publicKey[..^1]));
        AssertValidity(false, ProductTrusting([.. publicKey, 0]));
        AssertValidity(false, ProductTrusting([]));
    }

    /// <summary>
    /// secp256k1 keys are 256 bits too, but on another curve, so checking the size is not enough.
    /// </summary>
    [Fact]
    public void Validate_refuses_a_256_bit_key_on_another_curve()
    {
        using var secp256k1 = ECDsa.Create(ECCurve.CreateFromFriendlyName("secp256k1"));

        AssertValidity(false, ProductTrusting(SigningKeyUtil.ExportPublic(secp256k1)));
    }

    /// <summary>
    /// Online checks need an HTTP address, an interval of a minute or more, and a grace period at least that long.
    /// </summary>
    /// <param name="url">The server's address.</param>
    /// <param name="intervalSeconds">The interval.</param>
    /// <param name="graceSeconds">The grace period.</param>
    /// <param name="isValid">Whether the settings are accepted.</param>
    [Theory]
    [InlineData("https://licensing.example.com/", 60, 60, true)]
    [InlineData("http://localhost:7080", 60, 60, true)]
    [InlineData("ftp://licensing.example.com/", 60, 60, false)]
    [InlineData("/licensing", 60, 60, false)]
    [InlineData("https://licensing.example.com/", 59, 60, false)]
    [InlineData("https://licensing.example.com/", 120, 119, false)]
    public void Validate_checks_the_online_check_settings(string url, int intervalSeconds, int graceSeconds, bool isValid)
    {
        // A plain "/path" counts as an absolute file URL on Linux and as a relative one on Windows. Neither is accepted.
        AssertValidity(isValid, _vendor.CreateProduct(new OnlineLicenseCheck
        {
            ServerUrl = new Uri(url, UriKind.RelativeOrAbsolute),
            Interval = TimeSpan.FromSeconds(intervalSeconds),
            GracePeriod = TimeSpan.FromSeconds(graceSeconds),
        }));
    }

    /// <summary>
    /// Feature bits are described by name.
    /// </summary>
    [Fact]
    public void Describe_names_the_features()
    {
        var product = _vendor.CreateProduct();

        Assert.Equal("Reports, Data Export", product.Describe(TestFeature.Reports | TestFeature.Export));
        Assert.Equal("All features", product.Describe(LicenseData.AllFeatures));
        Assert.Equal("None", product.Describe(TestFeature.None));
        Assert.Equal("None", product.Describe(1UL << 40));
    }

    /// <summary>
    /// An edition added after this build shipped still gets a readable name.
    /// </summary>
    [Fact]
    public void EditionName_falls_back_to_the_code()
    {
        var product = _vendor.CreateProduct();

        Assert.Equal("Professional", product.EditionName(2));
        Assert.Equal("Edition 9", product.EditionName(9));
    }

    /// <summary>
    /// Negative and repeated limits are refused at startup.
    /// </summary>
    [Fact]
    public void Validate_checks_the_limits()
    {
        var limit = new LicensedLimit(TestLimit.MaxChecks, "Max Checks", 10);

        AssertValidity(true, Product(limits: [limit]));
        AssertValidity(false, Product(limits: [limit, limit]));
        AssertValidity(false, Product(limits: [limit with { DefaultValue = -1 }]));
        AssertValidity(false, Product(limits: [limit with { Editions = new Dictionary<byte, long> { [2] = -1 } }]));
    }

    private static void AssertValidity(bool isValid, LicensedProduct product)
    {
        if (isValid)
        {
            product.Validate();
        }
        else
        {
            Assert.Throws<InvalidOperationException>(product.Validate);
        }
    }

    private LicensedProduct ProductTrusting(byte[] key) => Product(trustedKeys: new Dictionary<byte, byte[]> { [1] = key });

    private LicensedProduct Product(ushort productId = 1, string name = "Acme", string code = "acme", IReadOnlyDictionary<byte, byte[]>? trustedKeys = null,
        IReadOnlyList<LicensedLimit>? limits = null) => new()
    {
        ProductId = productId,
        Name = name,
        Code = code,
        Limits = limits ?? [],
        TrustedKeys = trustedKeys ?? _vendor.CreateProduct().TrustedKeys,
    };
}
