using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Signing;
using EntitleForge.Validation;

namespace EntitleForge.Tests.Keys;

/// <summary>
/// Pins the key format that shipped apps and issued keys depend on.
/// </summary>
/// <remarks>
/// If a test here fails, the change breaks customers. Don't update the expected values: add a new format version instead.
/// The expected bytes were built outside this code base, and the keys were issued with version 0.5.1 by a throwaway
/// signing key that was not kept.
/// </remarks>
public sealed class KeyFormatCompatibilityTests
{
    private const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEDhD7qNjrsBMtDAfSgE9yJJ/8//OuQewA+a7LZ0+TBz9F2LRE0gQsf369BMnpMkxAnvFVqI1u0J5rKGfuLfXAfA==";

    private const string Version2Key =
        "AIDTI-ERTEI-IQAVK-EO5TI-RGNKX-PGN33-X7AME-AOBQF-AQBQE-ANFGV-LWSAA-AAAAA-ABCBM-NWWK6-6WO3D-7OMNP-2GOIQ-QQNKB-XQTVB-4GK4X-BQT5C-MMVSG-WRKN6-MFXJV-3AQCT-AZ5B6-K6TBY-NJGFF-P7GPT-SYVOZ-LSPPZ-MAV2B-NBWVI-ZSCLF-ZQ";

    private const string Version3Key =
        "AMDTI-ERTEI-IQAVK-EO5TI-RGNKX-PGN33-X7AME-AOBQF-AQBQE-ANFGV-LWSAA-AAAAA-CAAEI-FRW2Z-J6PYA-YKRQG-WAPNN-AIE6B-5RGVF-R7ETT-TC5HA-GQ4Z5-MTPIV-N27XG-JTZGA-RDLE7-4IPL7-QMYIT-CSBML-LKKHD-DW7WW-VCYRH-BXDB2-W4FQP-XU6";

    private static readonly LicenseData License = new()
    {
        ProductId = 0x1234,
        KeyId = 7,
        LicenseId = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"),
        Edition = 3,
        Features = 0x0102030405060708,
        IssuedUtc = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
        CustomerName = "Acme",
    };

    /// <summary>
    /// A license without flags is written as version 2, byte for byte.
    /// </summary>
    [Fact]
    public void A_license_without_flags_is_written_as_version_2()
    {
        AssertPayload("0207341233221100554477668899AABBCCDDEEFF030807060504030201A535576900000000000441636D65", License);
    }

    /// <summary>
    /// An expiry, a machine id and a UTF-8 name don't change the version.
    /// </summary>
    [Fact]
    public void A_version_2_payload_with_every_field_is_unchanged()
    {
        var license = License with
        {
            ExpiresUtc = new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.Zero),
            MachineId = MachineId.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]),
            CustomerName = "Zoë",
        };

        AssertPayload("0207341233221100554477668899AABBCCDDEEFF030807060504030201A53557692569386B0A0102030405060708090A045A6FC3AB", license);
    }

    /// <summary>
    /// Only a license with flags is written as version 3.
    /// </summary>
    [Fact]
    public void A_license_with_flags_is_written_as_version_3()
    {
        AssertPayload("0307341233221100554477668899AABBCCDDEEFF030807060504030201A53557690000000001000441636D65",
            License with { Flags = LicenseFlags.OfflineOnly });
    }

    /// <summary>
    /// A version 2 key issued by 0.5.1 is still accepted.
    /// </summary>
    [Fact]
    public void An_issued_version_2_key_is_still_valid()
    {
        AssertValid(License, Version2Key);
    }

    /// <summary>
    /// A version 3 key issued by 0.5.1 is still accepted.
    /// </summary>
    [Fact]
    public void An_issued_version_3_key_is_still_valid()
    {
        AssertValid(License with { Flags = LicenseFlags.OfflineOnly }, Version3Key);
    }

    private static void AssertPayload(string expectedHex, LicenseData license)
    {
        using var signingKey = SigningKeyUtil.Generate();

        Assert.True(Base32.TryDecode(LicenseKeyCodec.Encode(license, signingKey), out var bytes));
        Assert.Equal(expectedHex, Convert.ToHexString(bytes[..^LicenseKeyCodec.SignatureLength]));
    }

    private static void AssertValid(LicenseData expected, string key)
    {
        var validator = new LicenseValidator(expected.ProductId, new Dictionary<byte, byte[]> { [expected.KeyId] = Convert.FromBase64String(PublicKey) });

        var result = validator.Validate(key, currentMachine: null, expected.IssuedUtc);

        Assert.Equal(LicenseStatus.Valid, result.Status);
        Assert.Equal(expected, result.License);
    }
}
