namespace EntitleForge.Testing;

/// <summary>
/// The limits of the made-up product the tests license, like the Limit enum in a generated ProductLicense.cs.
/// </summary>
public enum TestLimit : byte
{
    /// <summary>
    /// A limit that some editions raise.
    /// </summary>
    MaxChecks = 1,

    /// <summary>
    /// A limit with the same value in every edition.
    /// </summary>
    MaxUsers = 2,
}
