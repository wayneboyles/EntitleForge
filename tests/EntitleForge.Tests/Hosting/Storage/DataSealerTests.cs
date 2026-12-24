using System.Runtime.Versioning;
using System.Security.Cryptography;
using EntitleForge.Hosting.Storage;
using EntitleForge.Machines;

namespace EntitleForge.Tests.Hosting.Storage;

/// <summary>
/// Tests for the two <see cref="IDataSealer"/> implementations.
/// </summary>
public sealed class DataSealerTests
{
    private static readonly MachineId Machine = MachineId.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);

    private static byte[] Data => "license"u8.ToArray();

    /// <summary>
    /// Sealed data can be read back, and looks different every time.
    /// </summary>
    [Fact]
    public void Aes_unseals_what_it_sealed()
    {
        var sealer = new MachineBoundAesSealer(Machine, "acme-ops");
        var sealedData = sealer.Seal(Data);

        Assert.Equal(Data, sealer.Unseal(sealedData));
        Assert.NotEqual(sealedData, sealer.Seal(Data));
    }

    /// <summary>
    /// A file sealed by version 0.5.1 can still be read. If this fails, Linux installations lose their license on update.
    /// </summary>
    [Fact]
    public void Aes_unseals_data_from_version_0_5_1()
    {
        var sealedData = Convert.FromBase64String("UtcvU9KOGuyaXS5s/oFMGLrE4TNUdT5sgdaI7B+em4AfCJA=");

        Assert.Equal(Data, new MachineBoundAesSealer(Machine, "acme-ops").Unseal(sealedData));
    }

    /// <summary>
    /// Data from another machine or product, and altered or truncated data, is refused.
    /// </summary>
    [Fact]
    public void Aes_refuses_foreign_or_altered_data()
    {
        var sealer = new MachineBoundAesSealer(Machine, "acme-ops");
        var sealedData = sealer.Seal(Data);
        var altered = sealedData.ToArray();
        altered[^1] ^= 1;

        Assert.ThrowsAny<CryptographicException>(() => new MachineBoundAesSealer(MachineId.FromBytes(new byte[10]), "acme-ops").Unseal(sealedData));
        Assert.ThrowsAny<CryptographicException>(() => new MachineBoundAesSealer(Machine, "acme-crm").Unseal(sealedData));
        Assert.ThrowsAny<CryptographicException>(() => sealer.Unseal(altered));
        Assert.ThrowsAny<CryptographicException>(() => sealer.Unseal(sealedData[..20]));
    }

    /// <summary>
    /// Windows: data sealed with DPAPI can be read back, but not for another product.
    /// </summary>
    [Fact]
    public void Dpapi_unseals_only_for_the_same_product()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("DPAPI only exists on Windows.");
            return;
        }

        AssertDpapi();
    }

    [SupportedOSPlatform("windows")]
    private static void AssertDpapi()
    {
        var sealer = new DpapiSealer("acme-ops");
        var other = new DpapiSealer("acme-crm");
        var sealedData = sealer.Seal(Data);

        Assert.Equal(Data, sealer.Unseal(sealedData));
        Assert.ThrowsAny<CryptographicException>(() => other.Unseal(sealedData));
    }
}
