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
            [new("Little", "Little", "Little"), new("PRINCE", "PRINCE", "PRINCE"), new TitleSearch.Word("978-0-15", "978015", "978-0-15")],
            search.Words);
    }

    [Fact]
    public void A_word_of_hyphens_only_is_compared_with_the_isbn_as_an_empty_text()
    {
        Assert.True(TitleSearch.TryCreate("--", out var search));

        Assert.Equal([new TitleSearch.Word("--", "", "--")], search.Words);
    }

    [Theory]
    [InlineData("03764583", "0376-4583")]
    [InlineData("0376-4583", "0376-4583")]
    [InlineData("0376458x", "0376-458X")]
    [InlineData("0376-458X", "0376-458X")]
    [InlineData("-0376-45-83-", "0376-4583")]
    public void Rule_048_5_a_whole_issn_is_compared_with_the_issn_in_the_stored_form(string word, string issnText)
    {
        Assert.True(TitleSearch.TryCreate(word, out var search));

        Assert.Equal(new TitleSearch.Word(word, word.Replace("-", "", StringComparison.Ordinal), issnText), Assert.Single(search.Words));
    }

    [Theory]
    [InlineData("0376")]
    [InlineData("376-4583")]
    [InlineData("037645831")]
    [InlineData("0376458Y")]
    [InlineData("X3764583")]
    [InlineData("9780156012195")]
    public void Rule_048_5_any_other_word_is_compared_with_the_issn_as_typed(string word)
    {
        Assert.True(TitleSearch.TryCreate(word, out var search));

        Assert.Equal(word, Assert.Single(search.Words).IssnText);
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

    [Theory]
    [InlineData("malay", new[] { "may" })]
    [InlineData("CHINESE", new[] { "chi" })]
    [InlineData("Engl", new[] { "eng" })]
    [InlineData("n", new[] { "chi", "eng" })]
    [InlineData("may", new string[0])]
    [InlineData("ese", new[] { "chi" })]
    [InlineData("potter", new string[0])]
    public void Rule_050_4_a_word_matches_each_language_whose_name_contains_it_without_regard_to_letter_case(string word, string[] codes)
    {
        Assert.True(TitleSearch.TryCreate(word, out var search));

        Assert.Equal(codes, Assert.Single(search.Words).LanguageCodes);
    }
}
