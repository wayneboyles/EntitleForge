using System.Text.RegularExpressions;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Keys;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Services;

/// <summary>
/// Products, their features (feature bits), limits and editions (tiers).
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="keys">Creates a new product's first signing key.</param>
/// <param name="logger">The logger.</param>
public sealed partial class ProductService(IDbContextFactory<AdminDbContext> dbFactory, SigningKeyService keys, ILogger<ProductService> logger)
{
    /// <summary>
    /// The most features a product can have: one per bit of the key's 64-bit feature mask.
    /// </summary>
    public const int MaxFeatures = 64;

    /// <summary>
    /// Lists the products with their features, editions and signing keys.
    /// </summary>
    /// <param name="includeArchived">False to leave out archived products.</param>
    /// <returns>The products, by name.</returns>
    public async Task<List<Product>> GetAllAsync(bool includeArchived = true)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Products.AsNoTracking()
            .Where(p => includeArchived || !p.IsArchived)
            .Include(p => p.Features).Include(p => p.Editions).Include(p => p.SigningKeys)
            .OrderBy(p => p.Name).AsSplitQuery().ToListAsync();
    }

    /// <summary>
    /// Gets a product with its features, limits, editions and signing keys, each sorted.
    /// </summary>
    /// <param name="id">The product id.</param>
    /// <returns>The product, or null.</returns>
    public async Task<Product?> GetAsync(ushort id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var p = await db.Products.AsNoTracking()
            .Include(p => p.Features).Include(p => p.Limits).Include(p => p.Editions).ThenInclude(e => e.Limits).Include(p => p.SigningKeys)
            .AsSplitQuery().SingleOrDefaultAsync(p => p.Id == id);
        p?.Features.Sort((a, b) => a.Bit.CompareTo(b.Bit));
        p?.Limits.Sort((a, b) => a.Id.CompareTo(b.Id));
        p?.Editions.Sort((a, b) => a.Code.CompareTo(b.Code));
        p?.SigningKeys.Sort((a, b) => a.Id.CompareTo(b.Id));
        return p;
    }

    /// <summary>
    /// Creates a product with its features, a default "Full" edition (every feature, including future ones)
    /// and a new signing key, so it is ready to issue licenses straight away.
    /// </summary>
    /// <param name="request">The product's name, code, namespace and initial features.</param>
    /// <returns>The new product.</returns>
    /// <exception cref="ArgumentException">The request is invalid, or the code is taken.</exception>
    public async Task<Product> CreateAsync(NewProductRequest request)
    {
        var name = request.Name.Trim();
        var code = request.Code.Trim().ToLowerInvariant();
        if (name.Length == 0)
        {
            throw new ArgumentException("Enter a product name.");
        }

        if (!CodePattern().IsMatch(code))
        {
            throw new ArgumentException("The code may only contain lowercase letters, digits, dots and dashes.");
        }

        var ns = string.IsNullOrWhiteSpace(request.ClientNamespace) ? SuggestNamespace(name) : request.ClientNamespace.Trim();
        if (!NamespacePattern().IsMatch(ns))
        {
            throw new ArgumentException("The namespace is not a valid C# namespace.");
        }

        var features = ParseFeatureLines(request.InitialFeatures);

        Product product;
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            if (await db.Products.AnyAsync(p => p.Code == code))
            {
                throw new ArgumentException($"A product with the code '{code}' already exists.");
            }

            var ids = await db.Products.Select(p => p.Id).ToListAsync();
            int next = ids.Count == 0 ? 1 : ids.Max() + 1;
            if (next > ushort.MaxValue)
            {
                throw new InvalidOperationException("No product ids left.");
            }

            product = new Product
            {
                Id = (ushort)next,
                Name = name,
                Code = code,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                ClientNamespace = ns,
                Features = features.Select((f, i) => new ProductFeature { Bit = (byte)i, Key = f.Key, Name = f.Name, Description = f.Description }).ToList(),
                Editions = [new ProductEdition { Code = 1, Name = "Full", IncludesAllFeatures = true }],
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();
        }

        await keys.CreateAsync(product.Id, $"{name} key 1");
        logger.LogInformation("Created product {Id} {Name} with {Count} features", product.Id, name, features.Count);
        return product;
    }

    /// <summary>
    /// Saves a product's name, description, namespace, archived state and online check settings.
    /// </summary>
    /// <param name="changes">The product with the new values (matched by <see cref="Product.Id"/>).</param>
    /// <returns>A task that completes when the changes are saved.</returns>
    /// <exception cref="ArgumentException">A value is invalid, or the product doesn't exist.</exception>
    public async Task UpdateDetailsAsync(Product changes)
    {
        if (string.IsNullOrWhiteSpace(changes.Name))
        {
            throw new ArgumentException("Enter a product name.");
        }

        if (!NamespacePattern().IsMatch(changes.ClientNamespace.Trim()))
        {
            throw new ArgumentException("The namespace is not a valid C# namespace.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var p = await db.Products.FindAsync(changes.Id) ?? throw new ArgumentException("Product not found.");
        p.Name = changes.Name.Trim();
        p.Description = string.IsNullOrWhiteSpace(changes.Description) ? null : changes.Description.Trim();
        p.ClientNamespace = changes.ClientNamespace.Trim();
        p.IsArchived = changes.IsArchived;
        if (changes.OnlineCheckIntervalHours is < 1 or > 24 * 90)
        {
            throw new ArgumentException("Check every 1 hour to 90 days.");
        }

        if (changes.OnlineCheckGraceDays is < 1 or > 365)
        {
            throw new ArgumentException("The grace period must be 1 to 365 days.");
        }

        if (changes.OnlineCheckGraceDays * 24 < changes.OnlineCheckIntervalHours)
        {
            throw new ArgumentException("The grace period must be at least as long as the check interval.");
        }

        p.OnlineCheckEnabled = changes.OnlineCheckEnabled;
        p.OnlineCheckIntervalHours = changes.OnlineCheckIntervalHours;
        p.OnlineCheckGraceDays = changes.OnlineCheckGraceDays;
        await db.SaveChangesAsync();
    }

    // ---- Features ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Adds a feature on the next unused bit. Bits of retired features are never reused.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="key">The feature key: a PascalCase identifier, such as "DataExport".</param>
    /// <param name="name">The display name, or empty to derive one from the key.</param>
    /// <param name="description">An optional description.</param>
    /// <returns>The new feature.</returns>
    /// <exception cref="ArgumentException">The key is invalid or already used.</exception>
    /// <exception cref="InvalidOperationException">The product already has <see cref="MaxFeatures"/> features.</exception>
    public async Task<ProductFeature> AddFeatureAsync(ushort productId, string key, string name, string? description)
    {
        key = key.Trim();
        if (!FeatureKeyPattern().IsMatch(key) || key is "None" or "All")
        {
            throw new ArgumentException("The key must be a PascalCase identifier (not None or All), e.g. DataExport.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.ProductFeatures.Where(f => f.ProductId == productId).ToListAsync();
        if (existing.Any(f => f.Key == key))
        {
            throw new ArgumentException($"This product already has a feature called {key}.");
        }

        int bit = existing.Count == 0 ? 0 : existing.Max(f => f.Bit) + 1;
        if (bit >= MaxFeatures)
        {
            throw new InvalidOperationException($"A product can have at most {MaxFeatures} features.");
        }

        var feature = new ProductFeature
        {
            ProductId = productId, Bit = (byte)bit, Key = key,
            Name = string.IsNullOrWhiteSpace(name) ? SplitPascal(key) : name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };
        db.ProductFeatures.Add(feature);
        await db.SaveChangesAsync();
        return feature;
    }

    /// <summary>
    /// Updates display text and the retired flag. The key and bit can't change: shipped code and issued keys depend on them.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="bit">The feature's bit.</param>
    /// <param name="name">The new display name.</param>
    /// <param name="description">The new description, or empty for none.</param>
    /// <param name="retired">True to stop offering the feature.</param>
    /// <returns>A task that completes when the changes are saved.</returns>
    /// <exception cref="ArgumentException">The name is missing, or there is no such feature.</exception>
    public async Task UpdateFeatureAsync(ushort productId, byte bit, string name, string? description, bool retired)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Enter a display name.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var f = await db.ProductFeatures.FindAsync(productId, bit) ?? throw new ArgumentException("Feature not found.");
        f.Name = name.Trim();
        f.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        f.IsRetired = retired;
        await db.SaveChangesAsync();
    }

    // ---- Limits ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Adds a limit on the next unused id. Ids of retired limits are never reused.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="key">The limit key: a PascalCase identifier, such as "MaxChecks".</param>
    /// <param name="name">The display name, or empty to derive one from the key.</param>
    /// <param name="description">An optional description.</param>
    /// <param name="defaultValue">The value for editions without their own: 0 or more.</param>
    /// <returns>The new limit.</returns>
    /// <exception cref="ArgumentException">The key is invalid or already used, or the value is negative.</exception>
    /// <exception cref="InvalidOperationException">All 255 limit ids are used.</exception>
    public async Task<ProductLimit> AddLimitAsync(ushort productId, string key, string name, string? description, long defaultValue)
    {
        key = key.Trim();
        if (!FeatureKeyPattern().IsMatch(key))
        {
            throw new ArgumentException("The key must be a PascalCase identifier, e.g. MaxChecks.");
        }

        RequireValidLimit(defaultValue);

        await using var db = await dbFactory.CreateDbContextAsync();
        var existing = await db.ProductLimits.Where(l => l.ProductId == productId).ToListAsync();
        if (existing.Any(l => l.Key == key))
        {
            throw new ArgumentException($"This product already has a limit called {key}.");
        }

        int id = existing.Count == 0 ? 1 : existing.Max(l => l.Id) + 1;
        if (id > byte.MaxValue)
        {
            throw new InvalidOperationException("No limit ids left (the maximum is 255).");
        }

        var limit = new ProductLimit
        {
            ProductId = productId, Id = (byte)id, Key = key,
            Name = string.IsNullOrWhiteSpace(name) ? SplitPascal(key) : name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DefaultValue = defaultValue,
        };
        db.ProductLimits.Add(limit);
        await db.SaveChangesAsync();
        return limit;
    }

    /// <summary>
    /// Updates a limit's display text, default value and retired flag. The key and id can't change: shipped code depends on them.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="id">The limit's id.</param>
    /// <param name="name">The new display name.</param>
    /// <param name="description">The new description, or empty for none.</param>
    /// <param name="defaultValue">The new value for editions without their own: 0 or more.</param>
    /// <param name="retired">True to stop offering the limit on editions.</param>
    /// <returns>A task that completes when the changes are saved.</returns>
    /// <exception cref="ArgumentException">The name is missing, the value is negative, or there is no such limit.</exception>
    public async Task UpdateLimitAsync(ushort productId, byte id, string name, string? description, long defaultValue, bool retired)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Enter a display name.");
        }

        RequireValidLimit(defaultValue);

        await using var db = await dbFactory.CreateDbContextAsync();
        var l = await db.ProductLimits.FindAsync(productId, id) ?? throw new ArgumentException("Limit not found.");
        l.Name = name.Trim();
        l.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        l.DefaultValue = defaultValue;
        l.IsRetired = retired;
        await db.SaveChangesAsync();
    }

    private static void RequireValidLimit(long value)
    {
        if (value < 0)
        {
            throw new ArgumentException("A limit can't be negative.");
        }
    }

    // ---- Editions ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Creates an edition (when <see cref="ProductEdition.Code"/> is 0, on the next free code) or updates one.
    /// </summary>
    /// <param name="edition">The edition's values. Its <see cref="ProductEdition.Limits"/> replace the saved ones.</param>
    /// <returns>The saved edition.</returns>
    /// <exception cref="ArgumentException">The name is missing or taken, no feature is chosen, or a limit is invalid.</exception>
    /// <exception cref="InvalidOperationException">All 255 edition codes are used.</exception>
    public async Task<ProductEdition> SaveEditionAsync(ProductEdition edition)
    {
        if (string.IsNullOrWhiteSpace(edition.Name))
        {
            throw new ArgumentException("Enter an edition name.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var all = await db.ProductEditions.Include(e => e.Limits).Where(e => e.ProductId == edition.ProductId).ToListAsync();
        if (all.Any(e => e.Code != edition.Code && string.Equals(e.Name, edition.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"There is already an edition called {edition.Name}.");
        }

        var entity = edition.Code == 0 ? null : all.SingleOrDefault(e => e.Code == edition.Code);
        if (entity is null)
        {
            int next = all.Count == 0 ? 1 : all.Max(e => e.Code) + 1;
            if (next > byte.MaxValue)
            {
                throw new InvalidOperationException("No edition codes left (the maximum is 255).");
            }

            entity = new ProductEdition { ProductId = edition.ProductId, Code = (byte)next };
            db.ProductEditions.Add(entity);
        }
        entity.Name = edition.Name.Trim();
        entity.IncludesAllFeatures = edition.IncludesAllFeatures;
        entity.FeatureMask = edition.IncludesAllFeatures ? 0 : edition.FeatureMask;
        entity.IsRetired = edition.IsRetired;
        if (!entity.IncludesAllFeatures && entity.FeatureMask == 0)
        {
            throw new ArgumentException("Choose at least one feature.");
        }

        var limitIds = await db.ProductLimits.Where(l => l.ProductId == edition.ProductId).Select(l => l.Id).ToListAsync();
        entity.Limits.RemoveAll(saved => edition.Limits.All(l => l.LimitId != saved.LimitId));
        foreach (var limit in edition.Limits)
        {
            RequireValidLimit(limit.Value);
            if (!limitIds.Contains(limit.LimitId))
            {
                throw new ArgumentException("Limit not found.");
            }

            if (entity.Limits.SingleOrDefault(l => l.LimitId == limit.LimitId) is { } saved)
            {
                saved.Value = limit.Value;
            }
            else
            {
                entity.Limits.Add(new ProductEditionLimit { LimitId = limit.LimitId, Value = limit.Value });
            }
        }

        await db.SaveChangesAsync();
        return entity;
    }

    // ---- Helpers -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Builds a human-readable list of the features in a mask.
    /// </summary>
    /// <param name="mask">The feature bits.</param>
    /// <param name="features">The product's features.</param>
    /// <returns>The feature names, comma separated, noting any unknown bits.</returns>
    public static string DescribeFeatures(ulong mask, IEnumerable<ProductFeature> features)
    {
        if (mask == LicenseData.AllFeatures)
        {
            return "All features (including future ones)";
        }

        if (mask == 0)
        {
            return "None";
        }

        var names = features.Where(f => (mask & f.Mask) != 0).OrderBy(f => f.Bit).Select(f => f.Name).ToList();
        var unknown = mask & ~features.Aggregate(0UL, (m, f) => m | f.Mask);
        if (unknown != 0)
        {
            names.Add($"+ unknown bits 0x{unknown:X}");
        }

        return names.Count == 0 ? "None" : string.Join(", ", names);
    }

    /// <summary>
    /// Builds a human-readable list of an edition's limits, such as "Max Checks: 50".
    /// </summary>
    /// <param name="edition">The edition, with its limits loaded.</param>
    /// <param name="limits">The product's limits.</param>
    /// <returns>The limits that aren't retired, comma separated, or "None".</returns>
    public static string DescribeLimits(ProductEdition edition, IEnumerable<ProductLimit> limits)
    {
        var text = string.Join(", ", limits.Where(l => !l.IsRetired).OrderBy(l => l.Id).Select(l =>
            $"{l.Name}: {LimitValue.Format(edition.Limits.FirstOrDefault(v => v.LimitId == l.Id)?.Value ?? l.DefaultValue)}"));
        return text.Length == 0 ? "None" : text;
    }

    /// <summary>
    /// Suggests a C# namespace for the generated file, such as "AcmeOps.Licensing" for "Acme Ops".
    /// </summary>
    /// <param name="productName">The product's name.</param>
    /// <returns>The suggested namespace.</returns>
    public static string SuggestNamespace(string productName)
    {
        var parts = Regex.Split(productName, "[^A-Za-z0-9]+").Where(s => s.Length > 0)
            .Select(s => char.ToUpperInvariant(s[0]) + s[1..]);
        var id = string.Concat(parts);
        if (id.Length == 0 || char.IsDigit(id[0]))
        {
            id = "Product" + id;
        }

        return id + ".Licensing";
    }

    /// <summary>
    /// Suggests a product code, such as "acme-ops" for "Acme Ops".
    /// </summary>
    /// <param name="productName">The product's name.</param>
    /// <returns>The suggested code.</returns>
    public static string SuggestCode(string productName) =>
        Regex.Replace(productName.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    private static List<(string Key, string Name, string? Description)> ParseFeatureLines(string? text)
    {
        var result = new List<(string, string, string?)>();
        foreach (var line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            var key = parts[0];
            if (!FeatureKeyPattern().IsMatch(key) || key is "None" or "All")
            {
                throw new ArgumentException($"'{key}' is not a valid feature key. Use PascalCase identifiers such as DataExport.");
            }

            if (result.Any(r => r.Item1 == key))
            {
                throw new ArgumentException($"Feature {key} is listed twice.");
            }

            result.Add((key, parts.Length > 1 && parts[1].Length > 0 ? parts[1] : SplitPascal(key), parts.Length > 2 ? parts[2] : null));
        }
        if (result.Count > MaxFeatures)
        {
            throw new ArgumentException($"A product can have at most {MaxFeatures} features.");
        }

        return result;
    }

    private static string SplitPascal(string key) => Regex.Replace(key, "(?<=[a-z0-9])([A-Z])", " $1");

    [GeneratedRegex("^[a-z0-9][a-z0-9.-]*$")] private static partial Regex CodePattern();
    [GeneratedRegex("^[A-Z][A-Za-z0-9]*$")] private static partial Regex FeatureKeyPattern();
    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")] private static partial Regex NamespacePattern();
}
