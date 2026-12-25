using System.Security.Cryptography;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Signing;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Services;

/// <summary>
/// Manages each product's ECDSA signing keys. Private keys are kept in the database encrypted with ASP.NET Core
/// Data Protection (its key ring is itself protected with DPAPI on Windows). They are only decrypted for a moment,
/// to sign a license or an online check answer, or to export a backup.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="dp">Data Protection, which encrypts the private keys.</param>
/// <param name="logger">The logger.</param>
public sealed class SigningKeyService(IDbContextFactory<AdminDbContext> dbFactory, IDataProtectionProvider dp, ILogger<SigningKeyService> logger)
{
    private readonly IDataProtector _protector = dp.CreateProtector("LicenseAdmin.SigningKeys.v1");

    /// <summary>
    /// Lists a product's signing keys.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <returns>The keys, by id.</returns>
    public async Task<List<SigningKey>> GetForProductAsync(ushort productId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.SigningKeys.AsNoTracking().Where(k => k.ProductId == productId).OrderBy(k => k.Id).ToListAsync();
    }

    /// <summary>
    /// Gets the key a product's new licenses are signed with.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <returns>The active key, or null when the product has none.</returns>
    public async Task<SigningKey?> GetActiveAsync(ushort productId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.SigningKeys.AsNoTracking().SingleOrDefaultAsync(k => k.ProductId == productId && k.IsActive);
    }

    /// <summary>
    /// Gets the public keys of every key the product has (trusted or not), as the app's validator would see them.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <returns>Key id to SubjectPublicKeyInfo (DER) bytes.</returns>
    public async Task<IReadOnlyDictionary<byte, byte[]>> GetPublicKeysAsync(ushort productId) =>
        (await GetForProductAsync(productId)).ToDictionary(k => k.Id, k => k.PublicKey);

    /// <summary>
    /// Creates a new key. It becomes active only if the product has no active key yet.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="name">The key's name.</param>
    /// <returns>The new key.</returns>
    public async Task<SigningKey> CreateAsync(ushort productId, string name)
    {
        using var ecdsa = SigningKeyUtil.Generate();
        return await AddAsync(productId, name, ecdsa);
    }

    /// <summary>
    /// Imports a key from a password-protected PEM backup (see <see cref="ExportBackupPemAsync"/>). If the product has the
    /// key but this server can't decrypt it (the database came from another server), it is repaired and keeps its id.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="name">The key's name.</param>
    /// <param name="pem">The encrypted PKCS#8 PEM.</param>
    /// <param name="password">The backup's password.</param>
    /// <returns>The imported key.</returns>
    /// <exception cref="CryptographicException">The PEM or password is wrong, or the key is not ECDSA P-256.</exception>
    /// <exception cref="InvalidOperationException">The product already has this key, and it works.</exception>
    public async Task<SigningKey> ImportAsync(ushort productId, string name, string pem, string password)
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromEncryptedPem(pem, password);
        if (!SigningKeyUtil.IsP256(ecdsa))
        {
            throw new CryptographicException("Only ECDSA P-256 keys are supported.");
        }

        var spki = SigningKeyUtil.ExportPublic(ecdsa);
        var existing = (await GetForProductAsync(productId)).FirstOrDefault(k => k.PublicKey.AsSpan().SequenceEqual(spki));
        if (existing is null)
        {
            return await AddAsync(productId, name, ecdsa);
        }

        if (CanDecrypt(existing))
        {
            throw new InvalidOperationException($"This product already has this key, as key #{existing.Id}.");
        }

        return await RestorePrivateKeyAsync(productId, existing.Id, ecdsa);
    }

    /// <summary>
    /// Makes a key the one new licenses are signed with.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="id">The key id.</param>
    /// <returns>A task that completes when the key is active.</returns>
    /// <exception cref="InvalidOperationException">The key doesn't exist or isn't trusted.</exception>
    public async Task SetActiveAsync(ushort productId, byte id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var keys = await db.SigningKeys.Where(k => k.ProductId == productId).ToListAsync();
        var target = keys.SingleOrDefault(k => k.Id == id) ?? throw new InvalidOperationException($"Signing key #{id} not found.");
        if (!target.IsTrusted)
        {
            throw new InvalidOperationException("Trust this key again before making it active.");
        }

        foreach (var k in keys)
        {
            k.IsActive = k.Id == id;
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Product {Product}: signing key {Id} is now active", productId, id);
    }

    /// <summary>
    /// Includes or leaves out the key in the generated ProductLicense file (that is, whether the app trusts it).
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="id">The key id.</param>
    /// <param name="trusted">True to trust the key.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    /// <exception cref="InvalidOperationException">The key doesn't exist, or is the active key.</exception>
    public async Task SetTrustedAsync(ushort productId, byte id, bool trusted)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var key = await db.SigningKeys.SingleOrDefaultAsync(k => k.ProductId == productId && k.Id == id)
                  ?? throw new InvalidOperationException($"Signing key #{id} not found.");
        if (!trusted && key.IsActive)
        {
            throw new InvalidOperationException("Make another key active before you stop trusting this one.");
        }

        key.IsTrusted = trusted;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Exports a backup of a key as password-protected PKCS#8 PEM (AES-256-CBC, PBKDF2 with 600k iterations). Keep it offline.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="id">The key id.</param>
    /// <param name="password">The password to encrypt the backup with.</param>
    /// <returns>The PEM text.</returns>
    public async Task<string> ExportBackupPemAsync(ushort productId, byte id, string password)
    {
        using var ecdsa = await LoadPrivateKeyAsync(productId, id);
        var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000);
        return ecdsa.ExportEncryptedPkcs8PrivateKeyPem(password, pbe);
    }

    /// <summary>
    /// Decrypts a private key for signing. The caller must dispose it.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="id">The key id.</param>
    /// <returns>The private key.</returns>
    /// <exception cref="InvalidOperationException">The key doesn't exist.</exception>
    public async Task<ECDsa> LoadPrivateKeyAsync(ushort productId, byte id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var key = await db.SigningKeys.AsNoTracking().SingleOrDefaultAsync(k => k.ProductId == productId && k.Id == id)
                  ?? throw new InvalidOperationException($"Signing key #{id} not found.");
        var pkcs8 = _protector.Unprotect(key.ProtectedPrivateKey);
        try { return SigningKeyUtil.ImportPrivate(pkcs8); }
        finally { CryptographicOperations.ZeroMemory(pkcs8); }
    }

    private bool CanDecrypt(SigningKey key)
    {
        try
        {
            CryptographicOperations.ZeroMemory(_protector.Unprotect(key.ProtectedPrivateKey));
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    // Shipped apps look keys up by id, so a repaired key must keep the id it had.
    private async Task<SigningKey> RestorePrivateKeyAsync(ushort productId, byte id, ECDsa ecdsa)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var key = await db.SigningKeys.SingleAsync(k => k.ProductId == productId && k.Id == id);
        var pkcs8 = SigningKeyUtil.ExportPrivate(ecdsa);
        try
        {
            key.ProtectedPrivateKey = _protector.Protect(pkcs8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs8);
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Product {Product}: restored the private key of signing key {Id} from a backup", productId, id);
        return key;
    }

    private async Task<SigningKey> AddAsync(ushort productId, string name, ECDsa ecdsa)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var ids = await db.SigningKeys.Where(k => k.ProductId == productId).Select(k => k.Id).ToListAsync();
        int next = ids.Count == 0 ? 1 : ids.Max() + 1;
        if (next > byte.MaxValue)
        {
            throw new InvalidOperationException("No signing key ids left for this product (the maximum is 255).");
        }

        byte[] protectedKey;
        var pkcs8 = SigningKeyUtil.ExportPrivate(ecdsa);
        try
        {
            protectedKey = _protector.Protect(pkcs8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs8);
        }

        var entity = new SigningKey
        {
            ProductId = productId,
            Id = (byte)next,
            Name = string.IsNullOrWhiteSpace(name) ? $"Key {next}" : name.Trim(),
            PublicKey = SigningKeyUtil.ExportPublic(ecdsa),
            ProtectedPrivateKey = protectedKey,
            IsActive = !await db.SigningKeys.AnyAsync(k => k.ProductId == productId && k.IsActive),
        };
        db.SigningKeys.Add(entity);
        await db.SaveChangesAsync();
        logger.LogInformation("Product {Product}: added signing key {Id} ({Name})", productId, entity.Id, entity.Name);
        return entity;
    }
}
