using Minioasis.Application.Members.Models;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

public sealed class MemberIdTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("42", 42)]
    [InlineData("2147483647", 2147483647)]
    public void Accepts_a_positive_number_without_a_leading_zero(string text, int expected)
    {
        Assert.True(MemberId.TryCreate(text, out var memberId));
        Assert.Equal(expected, memberId.Value);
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
        Assert.False(MemberId.TryCreate(text, out var memberId));
        Assert.Null(memberId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Refuses_a_number_from_koha_that_is_not_positive(int value)
    {
        Assert.False(MemberId.TryCreate(value, out _));
    }

    [Fact]
    public void Accepts_a_positive_number_from_koha()
    {
        Assert.True(MemberId.TryCreate(7, out var memberId));
        Assert.Equal(7, memberId.Value);
        Assert.Equal("7", memberId.ToString());
    }
}
