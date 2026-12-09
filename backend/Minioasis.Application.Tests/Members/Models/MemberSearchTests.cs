using Minioasis.Application.Members.Models;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

public sealed class MemberSearchTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t 　")]
    public void Rule_006_1_refuses_a_text_that_is_empty_after_the_white_space_around_it_is_removed(string text) =>
        Assert.False(MemberSearch.TryCreate(text, out _));

    [Fact]
    public void Rule_006_1_accepts_100_characters_after_the_white_space_is_removed_and_refuses_101()
    {
        Assert.True(MemberSearch.TryCreate($"  {new string('a', 100)}　", out var search));
        Assert.Equal(new string('a', 100), search.Text);
        Assert.False(MemberSearch.TryCreate(new string('a', 101), out _));
    }

    [Fact]
    public void Rule_006_1_counts_characters_as_utf16_code_units()
    {
        Assert.True(MemberSearch.TryCreate(string.Concat(Enumerable.Repeat("😀", 50)), out _));
        Assert.False(MemberSearch.TryCreate(string.Concat(Enumerable.Repeat("😀", 50)) + "a", out _));
    }

    [Theory]
    [InlineData("0219", "219")]
    [InlineData("219", "219")]
    [InlineData(" 00007 ", "7")]
    [InlineData("0000", null)]
    [InlineData("219a", null)]
    [InlineData("2 19", null)]
    [InlineData("٢١٩", null)]
    [InlineData("-219", null)]
    public void Rule_006_2_1_the_card_number_is_ascii_digits_without_leading_zeros(string text, string? expected)
    {
        Assert.True(MemberSearch.TryCreate(text, out var search));
        Assert.Equal(expected, search.CardNumber);
    }

    [Theory]
    [InlineData("900101-01-1234", "900101011234")]
    [InlineData(" 900101 01 - 1234 ", "900101011234")]
    [InlineData("a9 0-1x", "a901x")]
    [InlineData("a\tb　c", "a\tb　c")]
    [InlineData("-", null)]
    [InlineData("- -", null)]
    public void Rule_006_2_2_the_ic_is_the_text_without_spaces_and_hyphens(string text, string? expected)
    {
        Assert.True(MemberSearch.TryCreate(text, out var search));
        Assert.Equal(expected, search.Ic);
    }

    [Fact]
    public void Rule_006_2_4_splits_the_name_words_at_any_white_space()
    {
        Assert.True(MemberSearch.TryCreate(" tan \t mei　陈 ", out var search));

        Assert.Equal("tan \t mei　陈", search.Text);
        Assert.Equal(["tan", "mei", "陈"], search.NameWords);
    }
}
