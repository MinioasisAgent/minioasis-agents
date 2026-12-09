using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Titles.Models;

public sealed class TitleIdTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("42", 42)]
    [InlineData("2147483647", 2147483647)]
    public void Rule_1_accepts_a_positive_whole_number_without_a_leading_zero(string text, int expected)
    {
        Assert.True(TitleId.TryCreate(text, out var titleId));
        Assert.Equal(expected, titleId.Value);
        Assert.Equal(text, titleId.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" 12")]
    [InlineData("12 ")]
    [InlineData("007")]
    [InlineData("0")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("+5")]
    [InlineData("-1")]
    [InlineData("2147483648")]
    [InlineData("１２")]
    public void Rule_1_refuses_anything_else(string? text)
    {
        Assert.False(TitleId.TryCreate(text, out var titleId));
        Assert.Null(titleId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Accepts_a_positive_number_that_koha_returned(int value)
    {
        Assert.True(TitleId.TryCreate(value, out var titleId));
        Assert.Equal(value, titleId.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Refuses_a_number_that_is_not_positive(int value)
    {
        Assert.False(TitleId.TryCreate(value, out var titleId));
        Assert.Null(titleId);
    }
}
