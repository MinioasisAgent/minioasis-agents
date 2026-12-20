using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Titles.Models;

/// <summary>Brief 010, part 3, rule 1.</summary>
public sealed class TitleSearchTests
{
    [Fact]
    public void Splits_the_text_at_white_space_and_compares_the_isbn_without_hyphens()
    {
        Assert.True(TitleSearch.TryCreate(" \t Little  PRINCE　978-0-15 ", out var search));

        Assert.False(search.MatchesEveryTitle);
        Assert.Equal(
            [new("Little", "Little"), new("PRINCE", "PRINCE"), new TitleSearch.Word("978-0-15", "978015")],
            search.Words);
    }

    [Fact]
    public void A_word_of_hyphens_only_is_compared_with_the_isbn_as_an_empty_text()
    {
        Assert.True(TitleSearch.TryCreate("--", out var search));

        Assert.Equal([new TitleSearch.Word("--", "")], search.Words);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public void An_empty_text_matches_every_title(string text)
    {
        Assert.True(TitleSearch.TryCreate(text, out var search));

        Assert.True(search.MatchesEveryTitle);
        Assert.Empty(search.Words);
    }

    [Fact]
    public void Accepts_100_characters_without_the_white_space_around_them_and_refuses_101()
    {
        Assert.True(TitleSearch.TryCreate("  " + new string('a', 100) + "  ", out _));
        Assert.False(TitleSearch.TryCreate(new string('a', 101), out _));
    }
}
