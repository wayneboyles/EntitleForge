using System.Security.Cryptography;
using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Products;
using EntitleForge.Signing;

namespace EntitleForge.Testing;

/// <summary>
/// Stands in for EntitleForge.Admin: owns a throwaway signing key, defines the product and issues its license keys.
/// </summary>
internal sealed class TestVendor : IDisposable
{
    /// <summary>
    /// The product's id.
    /// </summary>
    public const ushort ProductId = 42;

    /// <summary>
    /// The signing key's id within the product.
    /// </summary>
    public const byte KeyId = 1;

    /// <summary>
    /// The product's code.
    /// </summary>
    public const string ProductCode = "entitleforge-tests";

    /// <summary>
    /// The product's private signing key.
    /// </summary>
    public ECDsa SigningKey { get; } = SigningKeyUtil.Generate();

    /// <summary>
    /// This computer's machine id for the product.
    /// </summary>
    public static MachineId ThisMachine => MachineIdProvider.GetCurrent(ProductCode).Id;

    /// <summary>
    /// Defines the product as a generated ProductLicense.cs would.
    /// </summary>
    /// <param name="onlineCheck">The online check settings, or null for a product that only checks offline.</param>
    /// <returns>The product.</returns>
    public LicensedProduct CreateProduct(OnlineLicenseCheck? onlineCheck = null) => new()
    {
        ProductId = ProductId,
        Name = "Test Product",
        Code = ProductCode,
        TrustedKeys = new Dictionary<byte, byte[]> { [KeyId] = SigningKeyUtil.ExportPublic(SigningKey) },
        Editions = new Dictionary<byte, string> { [1] = "Standard", [2] = "Professional" },
        Features =
        [
            new(TestFeature.Reports, "Reports"),
            new(TestFeature.Analytics, "Analytics"),
            new(TestFeature.Export, "Data Export"),
        ],
        Limits =
        [
            new(TestLimit.MaxChecks, "Max Checks", 10) { Editions = new Dictionary<byte, long> { [2] = 50, [3] = LicensedLimit.Unlimited } },
            new(TestLimit.MaxUsers, "Max Users", 5),
        ],
        OnlineCheck = onlineCheck,
    };

    /// <summary>
    /// Describes a license for the product, issued at <see cref="FakeTime.Start"/>.
    /// </summary>
    /// <param name="features">The licensed features.</param>
    /// <param name="expires">When it expires, or null for never.</param>
    /// <returns>The license. Use <c>with</c> to change anything else.</returns>
    public static LicenseData CreateLicense(TestFeature features = TestFeature.Reports, DateTimeOffset? expires = null) => new()
    {
        ProductId = ProductId,
        KeyId = KeyId,
        LicenseId = Guid.NewGuid(),
        Features = FeatureMask.Of(features),
        IssuedUtc = FakeTime.Start,
        ExpiresUtc = expires,
        CustomerName = "Acme",
    };

    /// <summary>
    /// Signs a license.
    /// </summary>
    /// <param name="license">The license.</param>
    /// <returns>The key text.</returns>
    public string Issue(LicenseData license) => LicenseKeyCodec.Encode(license, SigningKey);

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => SigningKey.Dispose();
}
