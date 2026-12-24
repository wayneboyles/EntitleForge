using EntitleForge.Hosting.Storage;

namespace EntitleForge.Tests.Fakes;

/// <summary>
/// Leaves data as it is, so a test can read and write the license file's JSON.
/// </summary>
internal sealed class PlainSealer : IDataSealer
{
    /// <summary>
    /// Always "none".
    /// </summary>
    public string Description => "none";

    /// <summary>
    /// Returns the data unchanged.
    /// </summary>
    /// <param name="plaintext">The data.</param>
    /// <returns>The same data.</returns>
    public byte[] Seal(byte[] plaintext) => plaintext;

    /// <summary>
    /// Returns the data unchanged.
    /// </summary>
    /// <param name="sealedData">The data.</param>
    /// <returns>The same data.</returns>
    public byte[] Unseal(byte[] sealedData) => sealedData;
}
