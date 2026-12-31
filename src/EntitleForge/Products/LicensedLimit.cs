namespace EntitleForge.Products;

/// <summary>
/// A number the license sets, such as how many checks a customer may create, with its value for each edition.
/// <see cref="Limit"/> is a value of the product's own Limit enum. Read it with <c>LicenseService.GetLimit</c>.
/// </summary>
/// <remarks>The values are part of the app, not of the license key: the key only says which edition it is for.</remarks>
/// <param name="Limit">A value of the product's Limit enum.</param>
/// <param name="Name">The name shown to users, such as "Max Checks".</param>
/// <param name="DefaultValue">The value for editions without their own, including editions added after this build. 0 or more.</param>
/// <param name="Description">An optional longer description.</param>
public sealed record LicensedLimit(Enum Limit, string Name, long DefaultValue, string Description = "")
{
    /// <summary>
    /// The value of a limit that allows any number. It is the largest number there is, so comparing a count with it just works.
    /// </summary>
    public const long Unlimited = long.MaxValue;

    /// <summary>
    /// The values of the editions that differ from <see cref="DefaultValue"/>, by edition code.
    /// </summary>
    public IReadOnlyDictionary<byte, long> Editions { get; init; } = new Dictionary<byte, long>();

    /// <summary>
    /// Gets the value for an edition.
    /// </summary>
    /// <param name="edition">The edition code stored in the key.</param>
    /// <returns>The edition's own value, or <see cref="DefaultValue"/>.</returns>
    public long ValueFor(byte edition) => Editions.TryGetValue(edition, out var value) ? value : DefaultValue;
}
