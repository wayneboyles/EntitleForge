using System.Security.Cryptography;
using System.Text;
using EntitleForge.Keys;
using EntitleForge.Machines;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Keys;

/// <summary>
/// Tests for <see cref="LicenseKeyCodec"/>. The fixed layout is covered by <see cref="KeyFormatCompatibilityTests"/>.
/// </summary>
public sealed class LicenseKeyCodecTests : IDisposable
{
    private readonly TestVendor _vendor = new();

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _vendor.Dispose();

    /// <summary>
    /// Every field survives encoding and decoding.
    /// </summary>
    /// <param name="flags">The license's flags, which select the format version.</param>
    [Theory]
    [InlineData(LicenseFlags.None)]
    [InlineData(LicenseFlags.OfflineOnly)]
    public void A_key_decodes_to_the_license_it_was_made_from(LicenseFlags flags)
    {
        var license = TestVendor.CreateLicense(TestFeature.Reports | TestFeature.Export, FakeTime.Start.AddYears(1)) with
        {
            Edition = 255,
            MachineId = MachineId.FromRaw("some machine", TestVendor.ProductCode),
            CustomerName = "Zoë & Søn 株式会社",
            Flags = flags,
        };

        Assert.True(LicenseKeyCodec.TryDecode(_vendor.Issue(license), out var decoded));
        Assert.Equal(license, decoded!.License);
    }

    /// <summary>
    /// A name over 64 bytes is cut between characters, so the key stays readable.
    /// </summary>
    [Fact]
    public void A_long_customer_name_is_cut_at_a_character_boundary()
    {
        // 63 one-byte letters leave one byte: not enough for the two-byte é.
        var license = TestVendor.CreateLicense() with { CustomerName = new string('a', 63) + "éb" };

        Assert.True(LicenseKeyCodec.TryDecode(_vendor.Issue(license), out var decoded));
        Assert.Equal(new string('a', 63), decoded!.License.CustomerName);
    }

    /// <summary>
    /// A signing key on another curve is refused.
    /// </summary>
    [Fact]
    public void Encode_refuses_a_signing_key_of_another_size()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        Assert.Throws<InvalidOperationException>(() => LicenseKeyCodec.Encode(TestVendor.CreateLicense(), p384));
    }

    /// <summary>
    /// Text that isn't a key is refused without an exception.
    /// </summary>
    /// <param name="key">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("not a key at all!")]
    public void TryDecode_refuses_text_that_is_not_a_key(string? key)
    {
        Assert.False(LicenseKeyCodec.TryDecode(key, out var decoded));
        Assert.Null(decoded);
    }

    /// <summary>
    /// Text over the length limit is refused, even when it is a key padded with separators.
    /// </summary>
    [Fact]
    public void TryDecode_refuses_overlong_text()
    {
        var key = _vendor.Issue(TestVendor.CreateLicense());

        Assert.True(LicenseKeyCodec.TryDecode(key.PadRight(LicenseKeyCodec.MaxKeyTextLength), out _));
        Assert.False(LicenseKeyCodec.TryDecode(key.PadRight(LicenseKeyCodec.MaxKeyTextLength + 1), out _));
    }

    /// <summary>
    /// A key cut short anywhere is refused without an exception.
    /// </summary>
    [Fact]
    public void TryDecode_refuses_a_truncated_key()
    {
        Assert.True(Base32.TryDecode(_vendor.Issue(TestVendor.CreateLicense()), out var bytes));

        for (var length = 1; length < bytes.Length; length++)
        {
            Assert.False(LicenseKeyCodec.TryDecode(Base32.Encode(bytes.AsSpan(0, length)), out _), $"Accepted {length} of {bytes.Length} bytes.");
        }
    }

    /// <summary>
    /// Bytes that break the layout are refused: an unknown version, a bad length, or a name that isn't UTF-8.
    /// </summary>
    /// <param name="offset">The byte to change in a version 2 key without a machine id.</param>
    /// <param name="value">Its new value.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)] // the prototype's format
    [InlineData(0, 4)] // a version from the future
    [InlineData(37, 9)] // machine id length
    [InlineData(37, 10)] // machine id that isn't there
    [InlineData(38, 3)] // name shorter than the data
    [InlineData(38, 5)] // name longer than the data
    [InlineData(39, 0xFF)] // not UTF-8
    public void TryDecode_refuses_a_broken_layout(int offset, int value)
    {
        Assert.True(Base32.TryDecode(_vendor.Issue(TestVendor.CreateLicense()), out var bytes));
        bytes[offset] = (byte)value;

        Assert.False(LicenseKeyCodec.TryDecode(Base32.Encode(bytes), out _));
    }

    /// <summary>
    /// A version 3 key must have flags, and only known ones. A key with a newer option must not be half understood.
    /// </summary>
    /// <param name="flags">The flags byte.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void TryDecode_refuses_missing_or_unknown_flags(int flags)
    {
        var license = TestVendor.CreateLicense() with { Flags = LicenseFlags.OfflineOnly };
        Assert.True(Base32.TryDecode(_vendor.Issue(license), out var bytes));
        bytes[37] = (byte)flags;

        Assert.False(LicenseKeyCodec.TryDecode(Base32.Encode(bytes), out _));
    }

    /// <summary>
    /// A retyped key is brought back to the text that was issued.
    /// </summary>
    [Fact]
    public void Normalize_restores_the_issued_text()
    {
        var key = _vendor.Issue(TestVendor.CreateLicense());

        Assert.Equal(key, LicenseKeyCodec.Normalize($"  {key.ToLowerInvariant().Replace('-', ' ')}\r\n"));
        Assert.Equal("not a key!", LicenseKeyCodec.Normalize(" not a key! "));
    }

    /// <summary>
    /// The signature covers everything before it.
    /// </summary>
    [Fact]
    public void The_signature_covers_the_whole_payload()
    {
        Assert.True(Base32.TryDecode(_vendor.Issue(TestVendor.CreateLicense()), out var bytes));
        Assert.True(LicenseKeyCodec.TryDecode(Base32.Encode(bytes), out var decoded));

        Assert.Equal(bytes[..^LicenseKeyCodec.SignatureLength], decoded!.SignedPayload);
        Assert.Equal(bytes[^LicenseKeyCodec.SignatureLength..], decoded.Signature);
        Assert.EndsWith("Acme", Encoding.UTF8.GetString(decoded.SignedPayload));
    }
}
