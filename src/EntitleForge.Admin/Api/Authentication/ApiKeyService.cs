using System.Net;
using System.Security.Cryptography;
using System.Text;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Api.Authentication;

/// <summary>
/// Creates, checks and revokes API keys. A key looks like <c>lak_&lt;prefix&gt;_&lt;secret&gt;</c>: the prefix finds the record,
/// the secret is compared (in constant time) against the stored SHA-256 hash. The full key is only ever shown once.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class ApiKeyService(IDbContextFactory<AdminDbContext> dbFactory, TimeProvider time, ILogger<ApiKeyService> logger)
{
    /// <summary>
    /// The prefix every API key starts with.
    /// </summary>
    public const string KeyScheme = "lak";

    private const string PrefixAlphabet = "abcdefghijklmnopqrstuvwxyz234567";
    private const int PrefixLength = 12;
    private const string SecretAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private const int SecretLength = 43; // 43 chars of 62 symbols = 256 bits
    private static readonly TimeSpan LastUsedResolution = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Creates an API key.
    /// </summary>
    /// <param name="request">The key's name, permissions, products and restrictions.</param>
    /// <param name="createdBy">The user name of the staff member creating it.</param>
    /// <returns>The stored client, and the full key. The key is not stored and can't be shown again.</returns>
    /// <exception cref="ArgumentException">The request is incomplete or invalid.</exception>
    public async Task<(ApiClient Client, string Key)> CreateAsync(NewApiClient request, string createdBy)
    {
        var name = request.Name.Trim();
        if (name.Length is 0 or > 100)
        {
            throw new ArgumentException("Give the key a name (up to 100 characters), e.g. the system that will use it.");
        }

        if (request.Scopes == ApiScopes.None)
        {
            throw new ArgumentException("Choose at least one permission.");
        }

        if (!request.AllProducts && request.ProductIds.Count == 0)
        {
            throw new ArgumentException("Choose the products this key may use, or allow all products.");
        }

        var networks = ParseNetworks(request.AllowedNetworks);
        if (request.ExpiresUtc is { } exp && exp <= time.GetUtcNow().UtcDateTime)
        {
            throw new ArgumentException("The expiry date must be in the future.");
        }

        var prefix = RandomNumberGenerator.GetString(PrefixAlphabet, PrefixLength);
        var secret = RandomNumberGenerator.GetString(SecretAlphabet, SecretLength);
        var client = new ApiClient
        {
            Name = name,
            KeyPrefix = prefix,
            KeyHash = Hash(secret),
            Scopes = request.Scopes,
            AllProducts = request.AllProducts,
            ProductIds = request.AllProducts ? [] : [.. request.ProductIds.Distinct()],
            AllowedNetworks = networks,
            ExpiresUtc = request.ExpiresUtc,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedUtc = time.GetUtcNow().UtcDateTime,
            CreatedBy = createdBy,
        };
        await using var db = await dbFactory.CreateDbContextAsync();
        db.ApiClients.Add(client);
        await db.SaveChangesAsync();
        logger.LogInformation("{User} created API key {Name} ({Prefix}) with scopes {Scopes}", createdBy, name, prefix, request.Scopes);
        return (client, $"{KeyScheme}_{prefix}_{secret}");
    }

    /// <summary>
    /// Lists every API key, active ones first.
    /// </summary>
    /// <returns>The API clients.</returns>
    public async Task<List<ApiClient>> ListAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.ApiClients.AsNoTracking().OrderBy(c => c.RevokedUtc != null).ThenBy(c => c.Name).ToListAsync();
    }

    /// <summary>
    /// Revokes an API key, so it stops working at once. Revoking an already revoked key does nothing.
    /// </summary>
    /// <param name="id">The API client's id.</param>
    /// <param name="revokedBy">The user name of the staff member revoking it.</param>
    /// <returns>A task that completes when the key is revoked.</returns>
    /// <exception cref="ArgumentException">There is no such key.</exception>
    public async Task RevokeAsync(int id, string revokedBy)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var client = await db.ApiClients.FindAsync(id) ?? throw new ArgumentException("That API key no longer exists.");
        if (client.RevokedUtc is not null)
        {
            return;
        }

        client.RevokedUtc = time.GetUtcNow().UtcDateTime;
        client.RevokedBy = revokedBy;
        await db.SaveChangesAsync();
        logger.LogWarning("{User} revoked API key {Name} ({Prefix})", revokedBy, client.Name, client.KeyPrefix);
    }

    /// <summary>
    /// Checks a presented key: its secret, whether it is revoked or expired, and where it was sent from.
    /// </summary>
    /// <param name="presented">The key as sent by the caller.</param>
    /// <param name="remote">The caller's address.</param>
    /// <returns>The client, or null with a reason for the log (never shown to the caller).</returns>
    public async Task<(ApiClient? Client, string? Failure)> AuthenticateAsync(string presented, IPAddress? remote)
    {
        var parts = presented.Split('_');
        if (parts.Length != 3 || parts[0] != KeyScheme || parts[1].Length != PrefixLength || parts[2].Length != SecretLength)
        {
            return (null, "malformed key");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var client = await db.ApiClients.SingleOrDefaultAsync(c => c.KeyPrefix == parts[1]);
        // Hash even when the prefix is unknown, so timing doesn't reveal which prefixes exist.
        var hash = Hash(parts[2]);
        if (client is null || !CryptographicOperations.FixedTimeEquals(hash, client.KeyHash))
        {
            return (null, "unknown key or wrong secret");
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (client.RevokedUtc is not null)
        {
            return (null, $"key '{client.Name}' is revoked");
        }

        if (client.ExpiresUtc is { } exp && exp <= now)
        {
            return (null, $"key '{client.Name}' expired");
        }

        if (!IsAllowedSource(client, remote))
        {
            return (null, $"key '{client.Name}' used from {remote}, which is not in its allowed networks");
        }

        if (client.LastUsedUtc is null || now - client.LastUsedUtc > LastUsedResolution)
        {
            client.LastUsedUtc = now;
            client.LastUsedFrom = remote?.ToString();
            await db.SaveChangesAsync();
        }
        return (client, null);
    }

    /// <summary>
    /// Checks whether a key may be used from an address.
    /// </summary>
    /// <param name="client">The API client.</param>
    /// <param name="remote">The caller's address.</param>
    /// <returns>True when the client allows any address, or the address is in one of its allowed networks.</returns>
    public static bool IsAllowedSource(ApiClient client, IPAddress? remote)
    {
        if (client.AllowedNetworks.Count == 0)
        {
            return true;
        }

        if (remote is null)
        {
            return false;
        }

        if (remote.IsIPv4MappedToIPv6)
        {
            remote = remote.MapToIPv4();
        }

        foreach (var entry in client.AllowedNetworks)
        {
            if (IPAddress.TryParse(entry, out var single) && single.Equals(remote))
            {
                return true;
            }

            if (IPNetwork.TryParse(entry, out var network) && network.Contains(remote))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Parses a list of IP addresses and CIDR ranges separated by lines, commas or spaces.
    /// </summary>
    /// <param name="text">The text entered.</param>
    /// <returns>The addresses and ranges in canonical form.</returns>
    /// <exception cref="ArgumentException">An entry is neither an address nor a range.</exception>
    internal static List<string> ParseNetworks(string? text)
    {
        var result = new List<string>();
        foreach (var raw in (text ?? "").Split(['\n', '\r', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPAddress.TryParse(raw, out var ip))
            {
                result.Add(ip.ToString());
            }
            else if (IPNetwork.TryParse(raw, out var net))
            {
                result.Add(net.ToString());
            }
            else
            {
                throw new ArgumentException($"'{raw}' is not an IP address or CIDR range (e.g. 203.0.113.10 or 10.0.0.0/8).");
            }
        }
        return result;
    }

    private static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));
}
