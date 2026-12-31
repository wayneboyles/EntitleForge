using System.Security.Cryptography;
using System.Text.RegularExpressions;
using EntitleForge.Keys;
using EntitleForge.Signing;
using EntitleForge.Validation;

namespace EntitleForge.Products;

/// <summary>
/// Everything about one product that its app needs to check and enforce its own license keys:
/// the product id, code, trusted public keys, edition names and feature names. EntitleForge.Admin generates it
/// (Products &gt; App integration) as <c>ProductLicense.Product</c>; pass it to <c>AddLicensing</c>.
/// </summary>
/// <remarks>Holds only public keys. It lets an app check keys, never create them.</remarks>
public sealed partial class LicensedProduct
{
    /// <summary>
    /// The product id in EntitleForge.Admin. A key issued for another product is rejected.
    /// </summary>
    public required ushort ProductId { get; init; }

    /// <summary>
    /// The product's display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The product code in EntitleForge.Admin, such as "acme-ops". It makes this product's Machine ID differ from other
    /// products' on the same machine, and names the folder the license file is kept in.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Public keys (SubjectPublicKeyInfo, DER) of the signing keys this build accepts, by key id.
    /// </summary>
    public required IReadOnlyDictionary<byte, byte[]> TrustedKeys { get; init; }

    /// <summary>
    /// Edition names, by the code stored in the key.
    /// </summary>
    public IReadOnlyDictionary<byte, string> Editions { get; init; } = new Dictionary<byte, string>();

    /// <summary>
    /// The features currently offered, for display.
    /// </summary>
    public IReadOnlyList<LicensedFeature> Features { get; init; } = [];

    /// <summary>
    /// The numbers the license's edition sets, such as how many checks a customer may create.
    /// </summary>
    public IReadOnlyList<LicensedLimit> Limits { get; init; } = [];

    /// <summary>
    /// When set, the app confirms its license with EntitleForge.Admin (so a revoked key stops working). Null: keys are only
    /// checked offline, and revoking a license has no effect on installations that already have it.
    /// </summary>
    public OnlineLicenseCheck? OnlineCheck { get; init; }

    /// <summary>
    /// Creates a validator that accepts this product's keys signed by its trusted keys.
    /// </summary>
    /// <returns>The validator.</returns>
    public LicenseValidator CreateValidator() => new(ProductId, TrustedKeys);

    /// <summary>
    /// Gets the display name of an edition.
    /// </summary>
    /// <param name="code">The edition code stored in the key.</param>
    /// <returns>The edition's name, or "Edition {code}" when it is not known to this build.</returns>
    public string EditionName(byte code) => Editions.TryGetValue(code, out var name) ? name : $"Edition {code}";

    /// <summary>
    /// Gets the value of a limit for an edition, for example to compare editions on a page. To enforce a limit use
    /// <c>LicenseService.GetLimit</c>, which also checks that the license is valid.
    /// </summary>
    /// <param name="limit">A value of the product's Limit enum.</param>
    /// <param name="edition">The edition code stored in the key.</param>
    /// <returns>The edition's value, or the limit's default when the edition has none or is not known to this build.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="limit"/> is null.</exception>
    /// <exception cref="ArgumentException">The product has no such limit.</exception>
    public long GetLimit(Enum limit, byte edition)
    {
        ArgumentNullException.ThrowIfNull(limit);
        var found = Limits.FirstOrDefault(l => l.Limit.Equals(limit))
                    ?? throw new ArgumentException($"{Name} has no limit {limit.GetType().Name}.{limit}. Use the Limit enum in ProductLicense.cs.", nameof(limit));
        return found.ValueFor(edition);
    }

    /// <summary>
    /// Gets the display names of the features in <paramref name="mask"/>, such as "Reports, Analytics".
    /// </summary>
    /// <param name="mask">The feature bits.</param>
    /// <returns>The names, comma separated; "All features" or "None" where that applies.</returns>
    public string Describe(ulong mask) =>
        mask == LicenseData.AllFeatures ? "All features"
        : string.Join(", ", Features.Where(f => (mask & f.Mask) != 0).Select(f => f.Name)) is { Length: > 0 } s ? s : "None";

    /// <summary>
    /// Gets the display names of the features in <paramref name="feature"/>, such as "Reports, Analytics".
    /// </summary>
    /// <param name="feature">A value of the product's Feature enum; several flags may be combined.</param>
    /// <returns>The names, comma separated; "All features" or "None" where that applies.</returns>
    public string Describe(Enum feature) => Describe(FeatureMask.Of(feature));

    /// <summary>
    /// Fails fast at startup on a definition that could never accept a key, such as a damaged or private key pasted in.
    /// </summary>
    /// <exception cref="InvalidOperationException">The definition is incomplete or a trusted key is not an ECDSA P-256 public key.</exception>
    public void Validate()
    {
        if (ProductId == 0)
        {
            throw new InvalidOperationException("LicensedProduct.ProductId must be the product's id in EntitleForge.Admin.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException("LicensedProduct.Name is required.");
        }

        if (!CodePattern().IsMatch(Code ?? ""))
        {
            throw new InvalidOperationException($"LicensedProduct.Code '{Code}' must be the product code from EntitleForge.Admin (lowercase letters, digits, dots and hyphens).");
        }

        if (TrustedKeys is not { Count: > 0 })
        {
            throw new InvalidOperationException($"{Name} trusts no signing keys, so no license key could ever be accepted. Regenerate ProductLicense.cs in EntitleForge.Admin.");
        }

        foreach (var limit in Limits)
        {
            if (limit.DefaultValue < 0 || limit.Editions.Values.Any(v => v < 0))
            {
                throw new InvalidOperationException($"{Name}: the limit {limit.Limit} can't be negative. For no limit, use LicensedLimit.Unlimited.");
            }
        }

        if (Limits.DistinctBy(l => l.Limit).Count() != Limits.Count)
        {
            throw new InvalidOperationException($"{Name} defines a limit twice.");
        }

        if (OnlineCheck is { } check)
        {
            if (check.ServerUrl is not { IsAbsoluteUri: true } url || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException($"{Name}: OnlineCheck.ServerUrl must be the EntitleForge.Admin address, such as https://licensing.example.com/.");
            }

            if (check.Interval < TimeSpan.FromMinutes(1))
            {
                throw new InvalidOperationException($"{Name}: OnlineCheck.Interval must be at least a minute.");
            }

            if (check.GracePeriod < check.Interval)
            {
                throw new InvalidOperationException($"{Name}: OnlineCheck.GracePeriod must be at least as long as the interval.");
            }
        }

        foreach (var (id, spki) in TrustedKeys)
        {
            try
            {
                using var key = ECDsa.Create();
                key.ImportSubjectPublicKeyInfo(spki, out var read);
                if (read != spki.Length || !SigningKeyUtil.IsP256(key))
                {
                    throw new CryptographicException("Not an ECDSA P-256 public key.");
                }
            }
            catch (CryptographicException ex)
            {
                throw new InvalidOperationException(
                    $"Trusted key {id} of {Name} is not a public key. Copy ProductLicense.cs from EntitleForge.Admin's App integration tab; never paste a key backup into it.", ex);
            }
        }
    }

    // \z, not $: $ also matches before a line break at the end.
    [GeneratedRegex(@"^[a-z0-9][a-z0-9.-]*\z")]
    private static partial Regex CodePattern();
}
