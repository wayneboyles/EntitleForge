using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Keys;
using EntitleForge.Machines;

using Microsoft.EntityFrameworkCore;

namespace EntitleForge.Admin.Services;

/// <summary>
/// Issues, signs, re-signs and revokes licenses. Methods are called with the signed-in user's name, which the caller gets
/// from CurrentUser.RequireAsync(Policies.IssueLicenses), or "api:&lt;client&gt;" for the API.
/// </summary>
/// <param name="dbFactory">Creates database contexts.</param>
/// <param name="keys">Loads the products' signing keys.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class LicenseIssuer(IDbContextFactory<AdminDbContext> dbFactory, SigningKeyService keys, TimeProvider time, ILogger<LicenseIssuer> logger)
{
    // Keys store the expiry as unsigned 32-bit unix seconds, which run out in 2106.
    private static readonly DateTimeOffset LatestExpiry = DateTimeOffset.FromUnixTimeSeconds(uint.MaxValue);

    /// <summary>
    /// Issues a license: validates the request, signs a key with the product's active signing key (unless the customer
    /// registers the machine later) and records it.
    /// </summary>
    /// <param name="request">What to issue.</param>
    /// <param name="issuedBy">Who is issuing it, for the record.</param>
    /// <returns>The issued license.</returns>
    /// <exception cref="ArgumentException">The request is invalid.</exception>
    /// <exception cref="InvalidOperationException">The product has no active signing key.</exception>
    public async Task<IssuedLicense> IssueAsync(IssueLicenseRequest request, string issuedBy)
    {
        MachineId? machine = null;
        if (!string.IsNullOrWhiteSpace(request.MachineId) && !MachineId.TryParse(request.MachineId, out machine))
        {
            throw new ArgumentException("That machine id is not valid. It should look like XXXX-XXXX-XXXX-XXXX.");
        }

        if (machine is not null && request.CustomerRegistersMachine)
        {
            throw new ArgumentException("Give a machine id, or let the customer register the machine, not both.");
        }

        var now = time.GetUtcNow();
        var expires = request.ExpiresUtc is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : (DateTimeOffset?)null;
        if (expires <= now)
        {
            throw new ArgumentException("The expiry date must be in the future.");
        }

        if (expires > LatestExpiry)
        {
            throw new ArgumentException($"The expiry date can't be later than {LatestExpiry:yyyy-MM-dd}. For a longer license, leave it out so it never expires.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var product = await db.Products.AsNoTracking().Include(p => p.Editions).Include(p => p.Features)
                          .AsSplitQuery().SingleOrDefaultAsync(p => p.Id == request.ProductId)
                      ?? throw new ArgumentException("Choose a product.");
        if (product.IsArchived)
        {
            throw new ArgumentException($"{product.Name} is archived. Unarchive it to issue licenses.");
        }

        var edition = product.Editions.SingleOrDefault(x => x.Code == request.EditionCode) ?? throw new ArgumentException("Choose an edition.");
        if (edition.IsRetired)
        {
            throw new ArgumentException($"The {edition.Name} edition is retired.");
        }

        var customer = await db.Customers.FindAsync(request.CustomerId) ?? throw new ArgumentException("Choose a customer.");
        var signingKey = await keys.GetActiveAsync(product.Id)
                         ?? throw new InvalidOperationException($"{product.Name} has no active signing key. Set one on the product's Signing keys tab.");

        var features = request.CustomFeatures ?? edition.GetOfferedMask(product.Features);
        if (features == 0)
        {
            throw new ArgumentException("The license must include at least one feature.");
        }

        if (features != LicenseData.AllFeatures)
        {
            var offered = product.Features.Where(f => !f.IsRetired).Aggregate(0UL, (m, f) => m | f.Mask);
            if ((features & ~offered) != 0)
            {
                throw new ArgumentException("The license includes features this product does not offer.");
            }
        }

        var data = new LicenseData
        {
            ProductId = product.Id,
            KeyId = signingKey.Id,
            LicenseId = Guid.NewGuid(),
            Edition = edition.Code,
            Features = features,
            // Whole seconds, the precision the key stores, so the database matches the key exactly.
            IssuedUtc = DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds()),
            ExpiresUtc = expires is { } x ? DateTimeOffset.FromUnixTimeSeconds(x.ToUnixTimeSeconds()) : null,
            MachineId = machine,
            CustomerName = customer.Name,
            Flags = request.OfflineOnly ? LicenseFlags.OfflineOnly : LicenseFlags.None,
        };

        // A license waiting for the customer's machine gets its key when the machine is registered.
        var key = request.CustomerRegistersMachine ? "" : await SignAsync(data);

        var entity = new IssuedLicense
        {
            Id = data.LicenseId,
            ProductId = product.Id,
            CustomerId = customer.Id,
            SigningKeyId = data.KeyId,
            EditionCode = edition.Code,
            Features = data.Features,
            MachineId = machine?.ToString(),
            CustomerRegistersMachine = request.CustomerRegistersMachine,
            OfflineOnly = request.OfflineOnly,
            MachineRegisteredUtc = machine is null ? null : data.IssuedUtc.UtcDateTime,
            MachineRegisteredBy = machine is null ? null : issuedBy,
            IssuedUtc = data.IssuedUtc.UtcDateTime,
            ExpiresUtc = data.ExpiresUtc?.UtcDateTime,
            Key = key,
            IssuedBy = issuedBy,
            ExternalReference = string.IsNullOrWhiteSpace(request.ExternalReference) ? null : request.ExternalReference.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
        };
        db.Licenses.Add(entity);
        await db.SaveChangesAsync();

        logger.LogInformation("{User} issued {Product} license {Id} to {Customer} (edition {Edition}, machine {Machine}, expires {Expires}{OfflineOnly})",
            issuedBy, product.Name, entity.Id, customer.Name, edition.Name, entity.MachineId ?? (entity.CustomerRegistersMachine ? "registered by the customer" : "any"), entity.ExpiresUtc?.ToString("u") ?? "never", entity.OfflineOnly ? ", offline only" : "");
        return entity;
    }

    /// <summary>
    /// Issues a license unless one with the same <see cref="IssueLicenseRequest.ExternalReference"/> already exists, in which
    /// case that one is returned with <c>Created = false</c>. This makes a checkout's retries safe: one purchase, one license.
    /// </summary>
    /// <param name="request">What to issue.</param>
    /// <param name="issuedBy">Who is issuing it, for the record.</param>
    /// <returns>The license, and whether it was created by this call.</returns>
    public async Task<(IssuedLicense License, bool Created)> IssueOrGetAsync(IssueLicenseRequest request, string issuedBy)
    {
        var reference = string.IsNullOrWhiteSpace(request.ExternalReference) ? null : request.ExternalReference.Trim();
        if (reference is not null && await FindByReferenceAsync(reference) is { } existing)
        {
            return (existing, false);
        }

        try
        {
            return (await IssueAsync(request, issuedBy), true);
        }
        catch (DbUpdateException) when (reference is not null)
        {
            // A concurrent retry won the race on the unique index: return its license.
            return (await FindByReferenceAsync(reference) ?? throw new InvalidOperationException("The license could not be saved."), false);
        }
    }

    /// <summary>
    /// Finds the license issued for a purchase.
    /// </summary>
    /// <param name="reference">The caller's purchase id (<see cref="IssuedLicense.ExternalReference"/>).</param>
    /// <returns>The license, or null.</returns>
    public async Task<IssuedLicense?> FindByReferenceAsync(string reference)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Licenses.AsNoTracking().SingleOrDefaultAsync(l => l.ExternalReference == reference);
    }

    private async Task<string> SignAsync(LicenseData data)
    {
        using var ecdsa = await keys.LoadPrivateKeyAsync(data.ProductId, data.KeyId);
        return LicenseKeyCodec.Encode(data, ecdsa);
    }

    /// <summary>
    /// Binds a license the customer registers the machine for (<see cref="IssuedLicense.CustomerRegistersMachine"/>) to a
    /// machine, signing its key. Registering again moves it to another machine: a new key, same license. A customer
    /// (<paramref name="maxCustomerChanges"/> set) may do that a limited number of times; staff (null) may always.
    /// Unless the product has online checks on, the old machine's key keeps working: the limit is what stops one purchase
    /// being spread over many machines. Only the customer's own moves count against their allowance.
    /// </summary>
    /// <param name="licenseId">The license.</param>
    /// <param name="machineIdText">The Machine ID as entered.</param>
    /// <param name="registeredBy">The customer's email, or the staff user name.</param>
    /// <param name="maxCustomerChanges">How many moves the customer may make, or null for staff (no limit).</param>
    /// <returns>The license, and whether this was a change from another machine.</returns>
    /// <exception cref="ArgumentException">The Machine ID is not valid, or there is no such license.</exception>
    /// <exception cref="InvalidOperationException">The license can't be registered or moved now.</exception>
    public async Task<(IssuedLicense License, bool Changed)> RegisterMachineAsync(Guid licenseId, string? machineIdText, string registeredBy, int? maxCustomerChanges)
    {
        if (!MachineId.TryParse(machineIdText?.Trim() ?? "", out var machine))
        {
            throw new ArgumentException("That Machine ID is not valid. It looks like XXXX-XXXX-XXXX-XXXX and is shown on the product's License page.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var lic = await db.Licenses.AsNoTracking().Include(l => l.Customer).Include(l => l.Product)
                      .SingleOrDefaultAsync(l => l.Id == licenseId)
                  ?? throw new ArgumentException("License not found.");
        if (!lic.CustomerRegistersMachine)
        {
            throw new InvalidOperationException("This license isn't one the customer registers a machine for.");
        }

        var now = time.GetUtcNow();
        switch (lic.StateAt(now.UtcDateTime))
        {
            case IssuedLicenseState.Revoked: throw new InvalidOperationException("This license was cancelled.");
            case IssuedLicenseState.Expired: throw new InvalidOperationException("This license has expired.");
        }

        var formatted = machine!.ToString();
        if (lic.MachineId == formatted)
        {
            return (lic, false);
        }

        var changing = lic.MachineId is not null;
        if (changing && maxCustomerChanges is { } max && lic.MachineChanges >= max)
        {
            throw new InvalidOperationException(max == 0
                ? "This license can't be moved to another machine here. Contact us to move it."
                : $"This license has already been moved {lic.MachineChanges} time{(lic.MachineChanges == 1 ? "" : "s")}, the most allowed here. Contact us to move it again.");
        }

        var signingKey = await keys.GetActiveAsync(lic.ProductId)
                         ?? throw new InvalidOperationException($"{lic.Product.Name} has no active signing key.");
        var key = await SignAsync(new LicenseData
        {
            ProductId = lic.ProductId,
            KeyId = signingKey.Id,
            LicenseId = lic.Id,
            Edition = lic.EditionCode,
            Features = lic.Features,
            IssuedUtc = new DateTimeOffset(DateTime.SpecifyKind(lic.IssuedUtc, DateTimeKind.Utc)),
            ExpiresUtc = lic.ExpiresUtc is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : null,
            MachineId = machine,
            CustomerName = lic.Customer.Name,
            Flags = lic.OfflineOnly ? LicenseFlags.OfflineOnly : LicenseFlags.None,
        });

        // Only if nobody changed it meanwhile: two quick registrations can't both use the same allowance.
        var oldMachine = lic.MachineId;
        var oldChanges = lic.MachineChanges;
        var updated = await db.Licenses
            .Where(l => l.Id == lic.Id && l.MachineId == oldMachine && l.MachineChanges == oldChanges && l.RevokedUtc == null)
            .ExecuteUpdateAsync(u => u
                .SetProperty(l => l.MachineId, formatted)
                .SetProperty(l => l.Key, key)
                .SetProperty(l => l.SigningKeyId, signingKey.Id)
                .SetProperty(l => l.MachineChanges, changing && maxCustomerChanges is not null ? oldChanges + 1 : oldChanges)
                .SetProperty(l => l.MachineRegisteredUtc, now.UtcDateTime)
                .SetProperty(l => l.MachineRegisteredBy, registeredBy));
        if (updated == 0)
        {
            throw new InvalidOperationException("The license changed while you were registering. Reload the page and try again.");
        }

        logger.LogInformation("{By} {Action} license {Id} to machine {Machine}{From}", registeredBy, changing ? "moved" : "registered",
            lic.Id, formatted, changing ? $" (from {oldMachine})" : "");
        return (await db.Licenses.AsNoTracking().SingleAsync(l => l.Id == lic.Id), changing);
    }

    /// <summary>
    /// Gives back the customer's allowance of machine changes (staff, e.g. after a support request).
    /// </summary>
    /// <param name="licenseId">The license.</param>
    /// <param name="by">The staff user name, for the log.</param>
    /// <returns>A task that completes when the count is reset.</returns>
    public async Task ResetMachineChangesAsync(Guid licenseId, string by)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.Licenses.Where(l => l.Id == licenseId).ExecuteUpdateAsync(u => u.SetProperty(l => l.MachineChanges, 0));
        logger.LogInformation("{User} reset the machine changes of license {Id}", by, licenseId);
    }

    /// <summary>
    /// Records the license as revoked. Apps check keys offline, so this does not switch off a key
    /// that is already installed, unless the product has online checks on.
    /// </summary>
    /// <param name="id">The license.</param>
    /// <param name="reason">Why it is revoked, such as "Refunded".</param>
    /// <param name="revokedBy">Who revoked it, for the record.</param>
    /// <returns>A task that completes when the license is recorded as revoked.</returns>
    /// <exception cref="ArgumentException">There is no such license.</exception>
    public async Task RevokeAsync(Guid id, string? reason, string revokedBy)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var lic = await db.Licenses.FindAsync(id) ?? throw new ArgumentException("License not found.");
        if (lic.RevokedUtc is not null)
        {
            return;
        }

        lic.RevokedUtc = time.GetUtcNow().UtcDateTime;
        lic.RevokedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        lic.RevokedBy = revokedBy;
        await db.SaveChangesAsync();
        logger.LogInformation("{User} revoked license {Id}", revokedBy, id);
    }
}
