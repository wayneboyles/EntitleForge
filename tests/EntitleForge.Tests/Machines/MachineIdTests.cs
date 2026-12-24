using EntitleForge.Machines;

namespace EntitleForge.Tests.Machines;

/// <summary>
/// Tests for <see cref="MachineId"/> and <see cref="MachineIdProvider"/>.
/// </summary>
public sealed class MachineIdTests
{
    private const string RawId = "0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0";

    /// <summary>
    /// The derivation is fixed: a change would break every machine-bound key. The expected id was computed outside this code base.
    /// </summary>
    [Fact]
    public void FromRaw_gives_the_same_id_as_always()
    {
        Assert.Equal("ARV4-ELOJ-76VH-3NHU", MachineId.FromRaw(RawId, "acme-ops").ToString());
    }

    /// <summary>
    /// The raw id's case and surrounding whitespace don't matter.
    /// </summary>
    [Fact]
    public void FromRaw_ignores_case_and_whitespace()
    {
        Assert.Equal(MachineId.FromRaw(RawId, "acme-ops"), MachineId.FromRaw($" {RawId.ToUpperInvariant()}\n", "acme-ops"));
    }

    /// <summary>
    /// Products see different ids on the same machine.
    /// </summary>
    [Fact]
    public void FromRaw_differs_per_product_and_machine()
    {
        Assert.NotEqual(MachineId.FromRaw(RawId, "acme-ops"), MachineId.FromRaw(RawId, "acme-crm"));
        Assert.NotEqual(MachineId.FromRaw(RawId, "acme-ops"), MachineId.FromRaw("another machine", "acme-ops"));
    }

    /// <summary>
    /// An id a customer sends can be read back, also when retyped.
    /// </summary>
    /// <param name="text">A way to write the id.</param>
    [Theory]
    [InlineData("ARV4-ELOJ-76VH-3NHU")]
    [InlineData("arv4eloj76vh3nhu")]
    [InlineData(" ARV4 EL0J 76VH 3NHU ")]
    public void TryParse_reads_the_display_form(string text)
    {
        Assert.True(MachineId.TryParse(text, out var id));
        Assert.Equal(MachineId.FromRaw(RawId, "acme-ops"), id);
    }

    /// <summary>
    /// Anything that isn't exactly one id is refused.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ARV4-ELOJ-76VH")]
    [InlineData("ARV4-ELOJ-76VH-3NHU-AAAA")]
    [InlineData("ARV4-ELOJ-76VH-3NH!")]
    public void TryParse_refuses_other_text(string? text)
    {
        Assert.False(MachineId.TryParse(text, out var id));
        Assert.Null(id);
    }

    /// <summary>
    /// Ids with the same bytes are equal.
    /// </summary>
    [Fact]
    public void Ids_with_the_same_bytes_are_equal()
    {
        var a = MachineId.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
        var b = MachineId.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
        var lastByteDiffers = MachineId.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 11]);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals(lastByteDiffers));
        Assert.False(a.Equals(null));
    }

    /// <summary>
    /// An id has exactly 10 bytes.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(11)]
    public void FromBytes_refuses_another_length(int length)
    {
        Assert.Throws<ArgumentException>(() => MachineId.FromBytes(new byte[length]));
    }

    /// <summary>
    /// This computer's id is the same on every read and differs per product.
    /// </summary>
    [Fact]
    public void GetCurrent_is_repeatable_and_scoped_to_the_product()
    {
        var first = MachineIdProvider.GetCurrent("acme-ops");

        Assert.Equal(first, MachineIdProvider.GetCurrent("acme-ops"));
        Assert.NotEqual(first.Id, MachineIdProvider.GetCurrent("acme-crm").Id);
        Assert.NotEmpty(first.Source);
    }
}
