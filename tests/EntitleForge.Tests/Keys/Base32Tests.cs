using System.Text;
using EntitleForge.Keys;

namespace EntitleForge.Tests.Keys;

/// <summary>
/// Tests for <see cref="Base32"/>.
/// </summary>
public sealed class Base32Tests
{
    /// <summary>
    /// The RFC 4648 test vectors, without padding.
    /// </summary>
    /// <param name="text">The ASCII text to encode.</param>
    /// <param name="expected">Its Base32 form.</param>
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Encode_matches_the_rfc_vectors(string text, string expected)
    {
        Assert.Equal(expected, Base32.Encode(Encoding.ASCII.GetBytes(text)));
    }

    /// <summary>
    /// Groups are separated, with no separator at the end.
    /// </summary>
    [Fact]
    public void Encode_splits_the_text_into_groups()
    {
        Assert.Equal("MZXW6-YTBOI", Base32.Encode("foobar"u8, groupSize: 5));
        Assert.Equal("MZXW 6YTB OI", Base32.Encode("foobar"u8, groupSize: 4, separator: ' '));
    }

    /// <summary>
    /// Case, spacing, dashes and padding don't matter.
    /// </summary>
    /// <param name="text">A way to write "foobar".</param>
    [Theory]
    [InlineData("MZXW6YTBOI")]
    [InlineData("mzxw6ytboi")]
    [InlineData(" MZXW6-YTBOI\r\n")]
    [InlineData("MZXW\t6YTB OI======")]
    public void TryDecode_ignores_case_and_separators(string text)
    {
        Assert.True(Base32.TryDecode(text, out var bytes));
        Assert.Equal("foobar"u8.ToArray(), bytes);
    }

    /// <summary>
    /// 0, 1 and 8 are read as the letters they look like.
    /// </summary>
    [Fact]
    public void TryDecode_accepts_look_alike_characters()
    {
        Assert.True(Base32.TryDecode("OIBO IBOI", out var expected));
        Assert.True(Base32.TryDecode("0180 1801", out var actual));
        Assert.Equal(expected, actual);
    }

    /// <summary>
    /// Text that isn't Base32, or holds no bytes, is refused.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("----")]
    [InlineData("A")]
    [InlineData("MZXW9")]
    [InlineData("MZXW!")]
    [InlineData("MZXWé")]
    public void TryDecode_refuses_other_text(string? text)
    {
        Assert.False(Base32.TryDecode(text, out var bytes));
        Assert.Empty(bytes);
    }

    /// <summary>
    /// Every length up to 100 bytes survives encoding and decoding.
    /// </summary>
    [Fact]
    public void Encoded_bytes_decode_to_the_same_bytes()
    {
        for (var length = 1; length <= 100; length++)
        {
            var bytes = Enumerable.Range(0, length).Select(i => (byte)(255 - i * 7)).ToArray();

            Assert.True(Base32.TryDecode(Base32.Encode(bytes, groupSize: 5), out var decoded));
            Assert.Equal(bytes, decoded);
        }
    }
}
