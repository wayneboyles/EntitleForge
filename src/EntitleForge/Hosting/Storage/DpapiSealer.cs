using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace EntitleForge.Hosting.Storage;

/// <summary>
/// Windows: DPAPI with machine scope. The file can only be decrypted on this machine, whichever account
/// the service runs as (LocalSystem, a virtual account, a gMSA). Folder ACLs control who can read it.
/// </summary>
/// <param name="productCode">The product code, mixed into the entropy so each product's file is sealed separately.</param>
[SupportedOSPlatform("windows")]
public sealed class DpapiSealer(string productCode) : IDataSealer
{
    private readonly byte[] _entropy = Encoding.UTF8.GetBytes($"{productCode}/license-store/v1");

    /// <summary>
    /// How the data is protected, for display.
    /// </summary>
    public string Description => "Windows DPAPI (machine scope)";

    /// <summary>
    /// Encrypts data with DPAPI, machine scope.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <returns>The encrypted data.</returns>
    public byte[] Seal(byte[] plaintext) =>
        ProtectedData.Protect(plaintext, _entropy, DataProtectionScope.LocalMachine);

    /// <summary>
    /// Decrypts data sealed on this machine with DPAPI.
    /// </summary>
    /// <param name="sealedData">The encrypted data.</param>
    /// <returns>The original data.</returns>
    public byte[] Unseal(byte[] sealedData) =>
        ProtectedData.Unprotect(sealedData, _entropy, DataProtectionScope.LocalMachine);
}
