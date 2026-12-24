namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// A license as the API returns it.
/// </summary>
/// <param name="Id">The license id.</param>
/// <param name="Key">The license key, or null while the license waits for the customer to register a machine.</param>
/// <param name="State">Active, Expired or Revoked.</param>
/// <param name="Product">The product the license is for.</param>
/// <param name="Edition">The edition.</param>
/// <param name="AllFeatures">True when the license unlocks every feature, including ones added later.</param>
/// <param name="Features">The keys of the features the license includes.</param>
/// <param name="Customer">The customer.</param>
/// <param name="MachineId">The machine the key is bound to, or null.</param>
/// <param name="CustomerRegistersMachine">True when the customer registers the machine in the customer portal.</param>
/// <param name="AwaitingMachine">True while there is no key yet because no machine is registered.</param>
/// <param name="PortalUrl">Where to send the customer to register the machine, while <paramref name="AwaitingMachine"/>.</param>
/// <param name="IssuedUtc">When the license was issued.</param>
/// <param name="ExpiresUtc">When it expires, or null for never.</param>
/// <param name="RevokedUtc">When it was revoked, or null.</param>
/// <param name="RevokedReason">Why it was revoked.</param>
/// <param name="ExternalReference">The caller's id for the purchase.</param>
/// <param name="IssuedBy">Who issued it: a user name, or "api:&lt;client&gt;".</param>
/// <param name="OfflineOnly">True when the license is never checked online.</param>
public sealed record LicenseDto(
    Guid Id, string? Key, string State,
    ProductRefDto Product, EditionDto Edition, bool AllFeatures, IReadOnlyList<string> Features,
    CustomerDto Customer, string? MachineId, bool CustomerRegistersMachine, bool AwaitingMachine, string? PortalUrl,
    DateTime IssuedUtc, DateTime? ExpiresUtc, DateTime? RevokedUtc, string? RevokedReason,
    string? ExternalReference, string? IssuedBy, bool OfflineOnly);
