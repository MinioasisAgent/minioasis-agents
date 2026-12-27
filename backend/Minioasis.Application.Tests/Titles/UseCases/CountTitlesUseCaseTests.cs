using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>countTitles</c>, brief 010, part 3, rule 6.</summary>
public sealed class CountTitlesUseCaseTests
{
    private const int LargestPosition = 16_777_216;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(100)]
    [InlineData(10_000)]
    [InlineData(1_234_567)]
    [InlineData(LargestPosition - 1)]
    [InlineData(LargestPosition)]
    public async Task Rule_6_returns_the_exact_total_with_at_most_8_reads_at_the_same_time(int total)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "  prince ");

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(total, result.Value.Total);
        Assert.InRange(count.MostReadsAtOnce, 1, 8);
        Assert.All(count.Searches, search => Assert.Equal("prince", Assert.Single(search.Words).Text));
    }

    [Fact]
    public async Task Rule_6_1_the_first_round_asks_for_the_powers_of_8_at_the_same_time()
    {
        var count = new FakeTitleCountKoha { Total = 100 };

        await ExecuteAsync(count, "");

        Assert.Equal([8, 64, 512, 4_096, 32_768, 262_144, 2_097_152, LargestPosition], count.Positions.Take(8).Order());
        Assert.Equal(8, count.MostReadsAtOnce);
    }

    [Fact]
    public async Task Rule_6_1_returns_16777216_when_every_position_of_the_first_round_holds_a_title()
    {
        var count = new FakeTitleCountKoha { Total = 20_000_000 };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(LargestPosition, result.Value.Total);
        Assert.Equal(8, count.Positions.Count);
    }

    [Theory]
    [InlineData(100, 4)]
    [InlineData(10_000, 6)]
    public async Task Rule_6_counts_in_as_few_rounds_as_the_brief_says(int total, int rounds)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(total, result.Value.Total);
        Assert.InRange(count.Positions.Count, (8 * (rounds - 1)) + 1, 8 * rounds);
    }

    [Fact]
    public async Task Rule_6_3_a_list_field_that_matches_no_entry_gives_0_without_a_title_read()
    {
        var lists = new FakeTitleKoha();
        var count = new FakeTitleCountKoha { Total = 50 };

        var result = await AdvancedAsync(lists, count, new TitleAdvancedSearchRequest { Publisher = "linking", Tag = "nothing", CopySource = "fair" });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(0, result.Value.Total);
        Assert.Equal(["searchList Publishers linking 1/100", "searchList Tags nothing 1/100"], lists.Calls);
        Assert.Empty(count.Positions);
    }

    [Fact]
    public async Task Rule_6_counts_an_advanced_search_with_the_entries_of_its_list_fields()
    {
        var lists = new FakeTitleKoha();
        var count = new FakeTitleCountKoha { Total = 12 };

        var result = await AdvancedAsync(lists, count, new TitleAdvancedSearchRequest { Publisher = "linking", Title = "Prince" });

        Assert.Equal(12, result.Value.Total);
        Assert.Equal(["searchList Publishers linking 1/100"], lists.Calls);
        Assert.Empty(count.Searches);
        Assert.All(count.AdvancedSearches, search =>
        {
            Assert.Equal("prince", Assert.Single(Assert.Single(search.Texts).Words), StringComparer.OrdinalIgnoreCase);
            Assert.Equal([5], Assert.Single(search.ListEntries).EntryIds);
        });
    }

    [Fact]
    public async Task An_advanced_search_with_no_field_filled_counts_every_title_as_an_empty_text_does()
    {
        var count = new FakeTitleCountKoha { Total = 3 };

        var result = await AdvancedAsync(new FakeTitleKoha(), count, new TitleAdvancedSearchRequest());

        Assert.Equal(3, result.Value.Total);
        Assert.Empty(count.AdvancedSearches);
        Assert.All(count.Searches, search => Assert.True(search.MatchesEveryTitle));
    }

    [Fact]
    public async Task Rule_6_4_a_failed_read_fails_the_count()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var count = new FakeTitleCountKoha { Total = 100, FailingPosition = 64, Failure = failure };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(count, "prince"));

        Assert.Same(failure, thrown);
    }

    public static TheoryData<string?, TitleAdvancedSearchRequest?, string> RefusedRequests => new()
    {
        { null, null, "invalid_request" },
        { new string('a', 101), null, "titles.invalid_search" },
        { "prince", new TitleAdvancedSearchRequest(), "invalid_request" },
        { "", new TitleAdvancedSearchRequest { CopyStatus = "available" }, "invalid_request" },
        { "", new TitleAdvancedSearchRequest { DateAddedFrom = "2026-12-02", DateAddedTo = "2026-12-01" }, "titles.invalid_date_range" },
    };

    [Theory]
    [MemberData(nameof(RefusedRequests))]
    public async Task Refuses_an_invalid_request_as_searchTitles_does_without_reading_koha(
        string? text,
        TitleAdvancedSearchRequest? advanced,
        string code)
    {
        var lists = new FakeTitleKoha();
        var count = new FakeTitleCountKoha { Total = 5 };

        var result = await new CountTitlesUseCase(lists, count)
            .ExecuteAsync(new CountTitlesRequest(text, advanced), TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(lists.Calls);
        Assert.Empty(count.Positions);
    }

    [Fact]
    public async Task Accepts_a_text_of_100_characters_after_trimming()
    {
        var count = new FakeTitleCountKoha { Total = 2 };

        var result = await ExecuteAsync(count, $"  {new string('a', 100)}  ");

        Assert.Equal(2, result.Value.Total);
    }

    private static Task<ApplicationResult<TitleCountResponse>> ExecuteAsync(FakeTitleCountKoha count, string text) =>
        new CountTitlesUseCase(new FakeTitleKoha(), count)
            .ExecuteAsync(new CountTitlesRequest(text), TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<TitleCountResponse>> AdvancedAsync(
        FakeTitleKoha lists,
        FakeTitleCountKoha count,
        TitleAdvancedSearchRequest advanced) =>
        new CountTitlesUseCase(lists, count)
            .ExecuteAsync(new CountTitlesRequest("", advanced), TestContext.Current.CancellationToken);
}
