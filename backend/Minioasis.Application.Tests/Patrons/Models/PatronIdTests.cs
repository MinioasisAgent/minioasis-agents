using Minioasis.Application.Patrons.Models;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

public sealed class PatronIdTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("42", 42)]
    [InlineData("2147483647", 2147483647)]
    public void Accepts_a_positive_number_without_a_leading_zero(string text, int expected)
    {
        Assert.True(PatronId.TryCreate(text, out var patronId));
        Assert.Equal(expected, patronId.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("abc")]
    [InlineData("+5")]
    [InlineData(" 12")]
    [InlineData("2147483648")]
    [InlineData("١٢")]
    public void Behavior_24_refuses_an_invalid_number(string? text)
    {
        Assert.False(PatronId.TryCreate(text, out var patronId));
        Assert.Null(patronId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Refuses_a_number_from_koha_that_is_not_positive(int value)
    {
        Assert.False(PatronId.TryCreate(value, out _));
    }

    [Fact]
    public void Accepts_a_positive_number_from_koha()
    {
        Assert.True(PatronId.TryCreate(7, out var patronId));
        Assert.Equal(7, patronId.Value);
        Assert.Equal("7", patronId.ToString());
    }
}
