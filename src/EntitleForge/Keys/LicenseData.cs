using EntitleForge.Machines;

namespace EntitleForge.Keys;

/// <summary>
/// The signed contents of a license key. Product-neutral: each product interprets the feature bits itself.
/// </summary>
public sealed record LicenseData
{
    /// <summary>
    /// Every feature bit set. A license with this mask also unlocks features added to the product later.
    /// </summary>
    public const ulong AllFeatures = ulong.MaxValue;

    /// <summary>
    /// Which product the key is for. A product's app rejects keys for other products.
    /// </summary>
    public required ushort ProductId { get; init; }

    /// <summary>
    /// Which of the product's signing keys signed it. Lets an app trust several keys, for rotation.
    /// </summary>
    public required byte KeyId { get; init; }

    /// <summary>
    /// Unique id of this license (matches the admin database record).
    /// </summary>
    public required Guid LicenseId { get; init; }

    /// <summary>
    /// Product-specific edition code (1-255). The product's generated ProductLicense file holds the names.
    /// </summary>
    public byte Edition { get; init; } = 1;

    /// <summary>
    /// Bit i set means feature i is unlocked. Bit numbers are defined per product.
    /// </summary>
    public ulong Features { get; init; } = AllFeatures;

    /// <summary>
    /// When the license was issued (UTC, whole seconds).
    /// </summary>
    public required DateTimeOffset IssuedUtc { get; init; }

    /// <summary>
    /// When the license expires (UTC). Null means the license never expires.
    /// </summary>
    public DateTimeOffset? ExpiresUtc { get; init; }

    /// <summary>
    /// The machine the key is bound to. Null means the key is not tied to one machine.
    /// </summary>
    public MachineId? MachineId { get; init; }

    /// <summary>
    /// Shown in the app as "Licensed to". UTF-8, at most 64 bytes.
    /// </summary>
    public string CustomerName { get; init; } = "";

    /// <summary>
    /// Options signed into the key.
    /// </summary>
    public LicenseFlags Flags { get; init; }

    /// <summary>
    /// True when the license is never checked online (<see cref="LicenseFlags.OfflineOnly"/>).
    /// </summary>
    public bool IsOfflineOnly => Flags.HasFlag(LicenseFlags.OfflineOnly);

    /// <summary>
    /// True when the key only works on the machine in <see cref="MachineId"/>.
    /// </summary>
    public bool IsMachineBound => MachineId is not null;

    /// <summary>
    /// Checks whether the license has expired at the given time.
    /// </summary>
    /// <param name="now">The current UTC time.</param>
    /// <returns>True when the license has an expiry and it has passed.</returns>
    public bool IsExpired(DateTimeOffset now) => ExpiresUtc is { } e && now >= e;

    /// <summary>
    /// Checks whether every bit in <paramref name="mask"/> is licensed.
    /// </summary>
    /// <param name="mask">The feature bits to check. An empty mask is never licensed.</param>
    /// <returns>True when all of the bits are licensed.</returns>
    public bool HasAllFeatures(ulong mask) => mask != 0 && (Features & mask) == mask;

    /// <summary>
    /// Checks whether at least one bit in <paramref name="mask"/> is licensed.
    /// </summary>
    /// <param name="mask">The feature bits to check.</param>
    /// <returns>True when any of the bits is licensed.</returns>
    public bool HasAnyFeature(ulong mask) => (Features & mask) != 0;
}
