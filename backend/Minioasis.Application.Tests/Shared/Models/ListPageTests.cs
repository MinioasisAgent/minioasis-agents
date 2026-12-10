using Minioasis.Application.Shared.Models;
using Xunit;

namespace Minioasis.Application.Tests.Shared.Models;

public sealed class ListPageTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 50)]
    public void Rule_016_2_accepts_a_page_of_at_least_1_and_a_page_size_from_1_to_100(int number, int size)
    {
        Assert.True(ListPage.TryCreate(number, size, out var page));
        Assert.Equal((number, size), (page.Number, page.Size));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Rule_016_2_refuses_a_page_below_1_or_a_page_size_outside_1_to_100(int number, int size) =>
        Assert.False(ListPage.TryCreate(number, size, out _));

    [Theory]
    [InlineData("1", "20", 1, 20)]
    [InlineData("02", "100", 2, 100)]
    public void Rule_016_6_parses_whole_numbers_from_the_query(string number, string size, int expectedNumber, int expectedSize)
    {
        Assert.True(ListPage.TryParse(number, size, out var page));
        Assert.Equal((expectedNumber, expectedSize), (page.Number, page.Size));
    }

    [Theory]
    [InlineData(null, "20")]
    [InlineData("1", null)]
    [InlineData("", "20")]
    [InlineData("1.5", "20")]
    [InlineData("1", "2e1")]
    [InlineData("+1", "20")]
    [InlineData(" 1", "20")]
    [InlineData("abc", "20")]
    [InlineData("1,2", "20")]
    [InlineData("0", "20")]
    [InlineData("1", "101")]
    [InlineData("99999999999", "20")]
    public void Rule_016_6_refuses_a_missing_value_or_one_that_is_not_a_whole_number_in_range(string? number, string? size) =>
        Assert.False(ListPage.TryParse(number, size, out _));
}
