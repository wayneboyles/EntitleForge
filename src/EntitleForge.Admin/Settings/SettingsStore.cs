using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Settings;

/// <summary>
/// Keeps the settings that Administrators change in the app. Each section is one database row, and its
/// <see cref="SensitiveAttribute">sensitive</see> values are encrypted with Data Protection. Every read asks the database,
/// so a change applies without a restart.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="dp">Data Protection, which encrypts the sensitive values.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class SettingsStore(IDbContextFactory<AdminDbContext> dbFactory, IDataProtectionProvider dp, TimeProvider time, ILogger<SettingsStore> logger)
{
    // Permanent: stored values can't be decrypted with another purpose.
    private const string Purpose = "EntitleForge.Settings.v1";

    private const string Conflict = "Someone else changed these settings in the meantime. Reload the page, then make your change again.";

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Reads a section.
    /// </summary>
    /// <typeparam name="T">The section.</typeparam>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The current values.</returns>
    public async Task<SettingsSnapshot<T>> GetAsync<T>(CancellationToken ct = default) where T : class, ISettingsSection, new()
    {
        var section = T.SectionName;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.Settings.AsNoTracking().SingleOrDefaultAsync(s => s.Name == section, ct);
        if (row is null)
        {
            return new SettingsSnapshot<T>(new T(), 0, null, null, []);
        }

        var values = JsonNode.Parse(row.Json)!.AsObject();
        List<string> unreadable = [];
        foreach (var name in Section<T>.Sensitive)
        {
            if (values[name]?.GetValue<string>() is not { } encrypted)
            {
                continue;
            }

            try
            {
                values[name] = Protector<T>(name).Unprotect(encrypted);
            }
            catch (CryptographicException)
            {
                values[name] = null;
                unreadable.Add(name);
            }
        }

        return new SettingsSnapshot<T>(values.Deserialize<T>(Json)!, row.Version, row.UpdatedUtc, row.UpdatedBy, unreadable);
    }

    /// <summary>
    /// Saves a section. The caller checks the values and the user's permission first.
    /// </summary>
    /// <typeparam name="T">The section.</typeparam>
    /// <param name="value">The new values.</param>
    /// <param name="version">The version the user was editing, from <see cref="SettingsSnapshot{T}.Version"/>.</param>
    /// <param name="by">Who makes the change.</param>
    /// <returns>A task that completes when the values are saved.</returns>
    /// <exception cref="InvalidOperationException">Someone else saved the section since that version.</exception>
    public async Task SaveAsync<T>(T value, int version, string by) where T : class, ISettingsSection, new()
    {
        var values = JsonSerializer.SerializeToNode(value, Json)!.AsObject();
        foreach (var name in Section<T>.Sensitive)
        {
            if (values[name]?.GetValue<string>() is { } plain)
            {
                values[name] = Protector<T>(name).Protect(plain);
            }
        }

        var section = T.SectionName;
        await using var db = await dbFactory.CreateDbContextAsync();
        var row = await db.Settings.SingleOrDefaultAsync(s => s.Name == section);
        if ((row?.Version ?? 0) != version)
        {
            throw new InvalidOperationException(Conflict);
        }

        if (row is null)
        {
            row = new StoredSection { Name = section };
            db.Settings.Add(row);
        }

        row.Json = values.ToJsonString();
        row.Version = version + 1;
        row.UpdatedUtc = time.GetUtcNow().UtcDateTime;
        row.UpdatedBy = by;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || version == 0)
        {
            // Another save got in between: it changed the version, or added the row first.
            throw new InvalidOperationException(Conflict, ex);
        }

        // Never the values: they can be secrets.
        logger.LogInformation("{User} changed the {Section} settings", by, section);
    }

    private IDataProtector Protector<T>(string property) where T : ISettingsSection =>
        dp.CreateProtector(Purpose, T.SectionName, property);

    // What is known about a section's type, checked once.
    private static class Section<T>
    {
        public static readonly string[] Sensitive = Find();

        private static string[] Find()
        {
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var p in properties)
            {
                var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                var sensitive = p.IsDefined(typeof(SensitiveAttribute));
                // A secret inside a nested object, or one that isn't text, would be stored in clear text without anyone noticing.
                if (type != typeof(string) && (sensitive || !(type.IsPrimitive || type.IsEnum)))
                {
                    throw new NotSupportedException($"{typeof(T).Name}.{p.Name}: settings must be simple values, and sensitive ones text.");
                }
            }

            return [.. properties.Where(p => p.IsDefined(typeof(SensitiveAttribute))).Select(p => p.Name)];
        }
    }
}
