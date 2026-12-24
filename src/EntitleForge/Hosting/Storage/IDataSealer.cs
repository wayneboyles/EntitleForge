namespace EntitleForge.Hosting.Storage;

/// <summary>
/// Encrypts the license file at rest, tied to this machine.
/// </summary>
public interface IDataSealer
{
    /// <summary>
    /// How the data is protected, for display (such as "Windows DPAPI (machine scope)").
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Encrypts data so only this machine can read it.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <returns>The encrypted data.</returns>
    byte[] Seal(byte[] plaintext);

    /// <summary>
    /// Decrypts data sealed on this machine.
    /// </summary>
    /// <param name="sealedData">The encrypted data.</param>
    /// <returns>The original data.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The data was sealed elsewhere or is damaged.</exception>
    byte[] Unseal(byte[] sealedData);
}
