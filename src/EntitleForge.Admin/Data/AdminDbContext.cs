using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Identity;

using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Data;

/// <summary>
/// Licensing data and the local user accounts (ASP.NET Core Identity tables) in one SQLite file.
/// </summary>
/// <param name="options">The context's options, such as the database connection.</param>
public sealed class AdminDbContext(DbContextOptions<AdminDbContext> options) : IdentityDbContext<AdminUser>(options)
{
    /// <summary>
    /// The products.
    /// </summary>
    public DbSet<Product> Products => Set<Product>();

    /// <summary>
    /// The products' features.
    /// </summary>
    public DbSet<ProductFeature> ProductFeatures => Set<ProductFeature>();

    /// <summary>
    /// The products' editions.
    /// </summary>
    public DbSet<ProductEdition> ProductEditions => Set<ProductEdition>();

    /// <summary>
    /// The products' limits. The editions' values are in <see cref="ProductEdition.Limits"/>.
    /// </summary>
    public DbSet<ProductLimit> ProductLimits => Set<ProductLimit>();

    /// <summary>
    /// The customers.
    /// </summary>
    public DbSet<Customer> Customers => Set<Customer>();

    /// <summary>
    /// The customer portal's one-time sign-in codes.
    /// </summary>
    public DbSet<PortalSignInCode> PortalSignInCodes => Set<PortalSignInCode>();

    /// <summary>
    /// The customer portal's activity log.
    /// </summary>
    public DbSet<PortalActivity> PortalActivity => Set<PortalActivity>();

    /// <summary>
    /// Every license issued (the "Licenses" table).
    /// </summary>
    public DbSet<IssuedLicense> Licenses => Set<IssuedLicense>();

    /// <summary>
    /// The products' signing keys.
    /// </summary>
    public DbSet<SigningKey> SigningKeys => Set<SigningKey>();

    /// <summary>
    /// The API keys.
    /// </summary>
    public DbSet<ApiClient> ApiClients => Set<ApiClient>();

    /// <summary>
    /// The settings changed in the app, one row per section. Use <see cref="EntitleForge.Admin.Settings.SettingsStore"/>, which encrypts the secrets.
    /// </summary>
    public DbSet<StoredSection> Settings => Set<StoredSection>();

    /// <summary>
    /// Configures keys, indexes, relationships and value conversions.
    /// </summary>
    /// <param name="b">The model builder.</param>
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // SQLite has no unsigned 64-bit type; store feature masks as their signed bit pattern.
        var maskConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<ulong, long>(
            v => unchecked((long)v), v => unchecked((ulong)v));

        b.Entity<Product>(e =>
        {
            e.Property(p => p.Id).ValueGeneratedNever();
            e.HasIndex(p => p.Code).IsUnique();
            e.HasIndex(p => p.Name);
        });

        b.Entity<ProductFeature>(e =>
        {
            e.HasKey(f => new { f.ProductId, f.Bit });
            e.HasIndex(f => new { f.ProductId, f.Key }).IsUnique();
            e.HasOne(f => f.Product).WithMany(p => p.Features).HasForeignKey(f => f.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(f => f.Mask);
        });

        b.Entity<ProductEdition>(e =>
        {
            e.HasKey(x => new { x.ProductId, x.Code });
            e.Property(x => x.FeatureMask).HasConversion(maskConverter);
            e.HasOne(x => x.Product).WithMany(p => p.Editions).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.EffectiveMask);
        });

        b.Entity<ProductLimit>(e =>
        {
            e.HasKey(l => new { l.ProductId, l.Id });
            e.HasIndex(l => new { l.ProductId, l.Key }).IsUnique();
            e.HasOne(l => l.Product).WithMany(p => p.Limits).HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ProductEditionLimit>(e =>
        {
            e.ToTable("ProductEditionLimits");
            e.HasKey(v => new { v.ProductId, v.EditionCode, v.LimitId });
            e.HasOne<ProductEdition>().WithMany(x => x.Limits).HasForeignKey(v => new { v.ProductId, v.EditionCode }).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ProductLimit>().WithMany().HasForeignKey(v => new { v.ProductId, v.LimitId }).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<SigningKey>(e =>
        {
            e.HasKey(k => new { k.ProductId, k.Id });
            e.HasOne(k => k.Product).WithMany(p => p.SigningKeys).HasForeignKey(k => k.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Customer>(e => e.HasIndex(c => c.Name));
        b.Entity<PortalSignInCode>(e =>
        {
            e.HasIndex(c => new { c.Email, c.CreatedUtc });
            e.HasIndex(c => c.LinkTokenHash).IsUnique();
        });

        b.Entity<PortalActivity>(e =>
        {
            e.HasIndex(a => a.TimeUtc);
            e.HasIndex(a => new { a.Email, a.TimeUtc });
            e.Property(a => a.Kind).HasConversion<int>();
        });

        b.Entity<IssuedLicense>(e =>
        {
            e.ToTable("Licenses");
            e.Ignore(l => l.AwaitingMachine);
            e.Property(l => l.Id).ValueGeneratedNever();
            e.Property(l => l.Features).HasConversion(maskConverter);
            e.HasOne(l => l.Customer).WithMany(c => c.Licenses).HasForeignKey(l => l.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(l => l.Product).WithMany(p => p.Licenses).HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(l => l.IssuedUtc);
            e.HasIndex(l => l.MachineId);
            e.HasIndex(l => new { l.ProductId, l.IssuedUtc });
            e.HasIndex(l => l.ExternalReference).IsUnique().HasFilter("ExternalReference IS NOT NULL");
        });

        b.Entity<ApiClient>(e =>
        {
            e.HasIndex(c => c.KeyPrefix).IsUnique();
            e.Property(c => c.Scopes).HasConversion<int>();
        });

        b.Entity<StoredSection>(e => e.Property(s => s.Version).IsConcurrencyToken());
    }
}