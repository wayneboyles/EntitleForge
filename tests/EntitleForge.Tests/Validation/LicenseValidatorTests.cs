using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Signing;
using EntitleForge.Testing;
using EntitleForge.Validation;

namespace EntitleForge.Tests.Validation;

/// <summary>
/// Tests for <see cref="LicenseValidator"/>.
/// </summary>
public sealed class LicenseValidatorTests : IDisposable
{
    private static readonly MachineId Machine = MachineId.FromRaw("this machine", TestVendor.ProductCode);

    private readonly TestVendor _vendor = new();

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _vendor.Dispose();

    /// <summary>
    /// A genuine key is valid and its contents are returned.
    /// </summary>
    [Fact]
    public void A_genuine_key_is_valid()
    {
        var license = TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(1));

        var result = Validate(_vendor.Issue(license));

        Assert.True(result.IsValid);
        Assert.Equal(license, result.License);
    }

    /// <summary>
    /// No text means no license; other text means a bad key.
    /// </summary>
    /// <param name="key">The text.</param>
    /// <param name="expected">The status.</param>
    [Theory]
    [InlineData(null, LicenseStatus.NotActivated)]
    [InlineData("  ", LicenseStatus.NotActivated)]
    [InlineData("hello", LicenseStatus.Malformed)]
    public void Text_that_is_not_a_key_is_reported(string? key, LicenseStatus expected)
    {
        AssertRejected(expected, Validate(key));
    }

    /// <summary>
    /// A key for another product is refused, even when signed by a trusted key.
    /// </summary>
    [Fact]
    public void A_key_for_another_product_is_refused()
    {
        AssertRejected(LicenseStatus.WrongProduct, Validate(_vendor.Issue(TestVendor.CreateLicense() with { ProductId = 43 })));
    }

    /// <summary>
    /// A key naming a signing key this build doesn't know is refused.
    /// </summary>
    [Fact]
    public void An_unknown_signing_key_is_refused()
    {
        AssertRejected(LicenseStatus.UnknownSigningKey, Validate(_vendor.Issue(TestVendor.CreateLicense() with { KeyId = 2 })));
    }

    /// <summary>
    /// A key someone else signed is refused, and none of its contents are shown.
    /// </summary>
    [Fact]
    public void A_forged_key_is_refused()
    {
        using var attacker = SigningKeyUtil.Generate();

        AssertRejected(LicenseStatus.InvalidSignature, Validate(LicenseKeyCodec.Encode(TestVendor.CreateLicense(), attacker)));
    }

    /// <summary>
    /// Changing any single byte of a key makes it unusable.
    /// </summary>
    [Fact]
    public void A_key_with_any_byte_changed_is_refused()
    {
        var validator = _vendor.CreateProduct().CreateValidator();
        Assert.True(Base32.TryDecode(_vendor.Issue(TestVendor.CreateLicense()), out var bytes));

        for (var i = 0; i < bytes.Length; i++)
        {
            var altered = bytes.ToArray();
            altered[i] ^= 1;

            var result = validator.Validate(Base32.Encode(altered), Machine, FakeTime.Start);

            Assert.False(result.IsValid, $"Accepted a key with byte {i} changed.");
            Assert.Null(result.License);
        }
    }

    /// <summary>
    /// An expired key is refused, but its contents are returned so the app can show them.
    /// </summary>
    [Fact]
    public void An_expired_key_is_refused_with_its_details()
    {
        var license = TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(-1));

        var result = Validate(_vendor.Issue(license));

        Assert.Equal(LicenseStatus.Expired, result.Status);
        Assert.Equal(license, result.License);
        Assert.Contains("2026-05-31", result.Message);
    }

    /// <summary>
    /// A machine-bound key works only on its machine.
    /// </summary>
    [Fact]
    public void A_machine_bound_key_works_only_on_its_machine()
    {
        var validator = _vendor.CreateProduct().CreateValidator();
        var key = _vendor.Issue(TestVendor.CreateLicense() with { MachineId = Machine });
        var other = MachineId.FromRaw("another machine", TestVendor.ProductCode);

        Assert.Equal(LicenseStatus.Valid, validator.Validate(key, Machine, FakeTime.Start).Status);
        Assert.Equal(LicenseStatus.WrongMachine, validator.Validate(key, other, FakeTime.Start).Status);
        Assert.Equal(LicenseStatus.WrongMachine, validator.Validate(key, null, FakeTime.Start).Status);
    }

    /// <summary>
    /// During a key rotation, licenses from the old and the new signing key both work.
    /// </summary>
    [Fact]
    public void Keys_from_every_trusted_signing_key_are_valid()
    {
        using var newKey = SigningKeyUtil.Generate();
        var validator = new LicenseValidator(TestVendor.ProductId, new Dictionary<byte, byte[]>
        {
            [1] = SigningKeyUtil.ExportPublic(_vendor.SigningKey),
            [2] = SigningKeyUtil.ExportPublic(newKey),
        });
        var license = TestVendor.CreateLicense();

        Assert.True(validator.Validate(_vendor.Issue(license), null, FakeTime.Start).IsValid);
        Assert.True(validator.Validate(LicenseKeyCodec.Encode(license with { KeyId = 2 }, newKey), null, FakeTime.Start).IsValid);
        Assert.Equal(LicenseStatus.InvalidSignature, validator.Validate(LicenseKeyCodec.Encode(license, newKey), null, FakeTime.Start).Status);
    }

    /// <summary>
    /// Changing the caller's dictionary or bytes afterwards can't make the validator trust another key.
    /// </summary>
    [Fact]
    public void The_trusted_keys_are_copied()
    {
        using var attacker = SigningKeyUtil.Generate();
        var attackerKey = SigningKeyUtil.ExportPublic(attacker);
        var bytes = SigningKeyUtil.ExportPublic(_vendor.SigningKey);
        var trustedKeys = new Dictionary<byte, byte[]> { [1] = bytes };
        var validator = new LicenseValidator(TestVendor.ProductId, trustedKeys);

        attackerKey.CopyTo(bytes, 0);
        trustedKeys[2] = attackerKey;

        var license = TestVendor.CreateLicense();
        Assert.True(validator.Validate(_vendor.Issue(license), null, FakeTime.Start).IsValid);
        Assert.Equal(LicenseStatus.InvalidSignature, validator.Validate(LicenseKeyCodec.Encode(license, attacker), null, FakeTime.Start).Status);
        Assert.Equal(LicenseStatus.UnknownSigningKey, validator.Validate(LicenseKeyCodec.Encode(license with { KeyId = 2 }, attacker), null, FakeTime.Start).Status);
    }

    /// <summary>
    /// Every status has a message written for users.
    /// </summary>
    [Fact]
    public void Every_status_has_a_message()
    {
        Assert.All(Enum.GetValues<LicenseStatus>(), status =>
        {
            var message = new LicenseValidationResult(status, null).Message;
            Assert.NotEqual(status.ToString(), message);
            Assert.EndsWith(".", message);
        });
    }

    private static void AssertRejected(LicenseStatus expected, LicenseValidationResult result)
    {
        Assert.Equal(expected, result.Status);
        Assert.False(result.IsValid);
        Assert.Null(result.License);
    }

    private LicenseValidationResult Validate(string? key) => _vendor.CreateProduct().CreateValidator().Validate(key, Machine, FakeTime.Start);
}
