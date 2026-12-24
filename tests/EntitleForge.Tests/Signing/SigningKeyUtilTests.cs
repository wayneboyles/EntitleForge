using System.Security.Cryptography;
using EntitleForge.Signing;

namespace EntitleForge.Tests.Signing;

/// <summary>
/// Tests for <see cref="SigningKeyUtil"/>.
/// </summary>
public sealed class SigningKeyUtilTests
{
    /// <summary>
    /// A new key is ECDSA P-256.
    /// </summary>
    [Fact]
    public void Generate_creates_a_p256_key()
    {
        using var key = SigningKeyUtil.Generate();

        // The curve's object identifier (1.2.840.10045.3.1.7), as it is written in the public key.
        Assert.Contains("06082A8648CE3D030107", Convert.ToHexString(SigningKeyUtil.ExportPublic(key)));
    }

    /// <summary>
    /// An exported private key signs for the same public key after import.
    /// </summary>
    [Fact]
    public void An_exported_private_key_can_be_imported()
    {
        using var key = SigningKeyUtil.Generate();
        using var imported = SigningKeyUtil.ImportPrivate(SigningKeyUtil.ExportPrivate(key));

        Assert.True(key.VerifyData("data"u8, imported.SignData("data"u8, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256));
    }

    /// <summary>
    /// The public export holds no private key.
    /// </summary>
    [Fact]
    public void ExportPublic_does_not_contain_the_private_key()
    {
        using var key = SigningKeyUtil.Generate();
        using var imported = ECDsa.Create();
        imported.ImportSubjectPublicKeyInfo(SigningKeyUtil.ExportPublic(key), out _);

        Assert.ThrowsAny<CryptographicException>(() => imported.ExportParameters(includePrivateParameters: true));
    }

    /// <summary>
    /// Keys of another size and other data are refused.
    /// </summary>
    [Fact]
    public void ImportPrivate_refuses_other_keys()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        Assert.ThrowsAny<CryptographicException>(() => SigningKeyUtil.ImportPrivate(p384.ExportPkcs8PrivateKey()));
        Assert.ThrowsAny<CryptographicException>(() => SigningKeyUtil.ImportPrivate([1, 2, 3]));
    }

    /// <summary>
    /// secp256k1 keys are 256 bits too, but on another curve, so checking the size is not enough.
    /// </summary>
    [Fact]
    public void ImportPrivate_refuses_a_256_bit_key_on_another_curve()
    {
        using var secp256k1 = ECDsa.Create(ECCurve.CreateFromFriendlyName("secp256k1"));

        Assert.ThrowsAny<CryptographicException>(() => SigningKeyUtil.ImportPrivate(secp256k1.ExportPkcs8PrivateKey()));
    }

    /// <summary>
    /// The fingerprint is the start of the SHA-256 hash.
    /// </summary>
    [Fact]
    public void Fingerprint_is_the_first_8_bytes_of_the_hash()
    {
        Assert.Equal("BA7816BF8F01CFEA", SigningKeyUtil.Fingerprint("abc"u8.ToArray()));
    }

    /// <summary>
    /// The generated line is valid C# for the TrustedKeys table.
    /// </summary>
    [Fact]
    public void ToTrustedKeyLine_writes_an_initializer_line()
    {
        Assert.Equal("[7] = Convert.FromBase64String(\"AQID\"), // Main", SigningKeyUtil.ToTrustedKeyLine(7, [1, 2, 3], "Main"));
    }
}
