using Minioasis.Application.Loans.Models;
using Xunit;

namespace Minioasis.Application.Tests.Loans.Models;

public sealed class BarcodeTests
{
    [Theory]
    [InlineData("MO-0001", "MO-0001")]
    [InlineData("  MO-0001 \t", "MO-0001")]
    [InlineData("　MO 0001 ", "MO 0001")]
    [InlineData("1", "1")]
    [InlineData("12345678901234567890123456789012", "12345678901234567890123456789012")]
    [InlineData(" 12345678901234567890123456789012 ", "12345678901234567890123456789012")]
    public void Rule_007_1_removes_the_white_space_around_a_barcode_and_accepts_1_to_32_characters(string text, string expected)
    {
        Assert.True(Barcode.TryCreate(text, out var barcode));
        Assert.Equal(expected, barcode.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t　\n")]
    [InlineData("123456789012345678901234567890123")]
    public void Rule_007_1_refuses_a_barcode_that_is_empty_or_longer_than_32_characters_once_trimmed(string text)
    {
        Assert.False(Barcode.TryCreate(text, out var barcode));
        Assert.Null(barcode);
    }
}
