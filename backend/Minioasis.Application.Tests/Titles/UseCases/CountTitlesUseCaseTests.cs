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
    private const int LargestPosition = 14_348_907;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(26)]
    [InlineData(27)]
    [InlineData(28)]
    [InlineData(81)]
    [InlineData(100)]
    [InlineData(10_000)]
    [InlineData(1_234_567)]
    [InlineData(LargestPosition - 1)]
    [InlineData(LargestPosition)]
    public async Task Rule_6_returns_the_exact_total_in_rounds_of_at_most_2_reads(int total)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "  prince ");

        Assert.Equal(total, TotalOf(result));
        Assert.All(count.Rounds, round => Assert.InRange(round.Length, 1, 2));
        Assert.All(count.Searches, search => Assert.Equal("prince", Assert.Single(search.Words).Text));
    }

    [Fact]
    public async Task Rule_6_1_the_first_rounds_ask_for_the_next_two_powers_of_3_at_the_same_time()
    {
        var count = new FakeTitleCountKoha { Total = 100_000 };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(100_000, TotalOf(result));
        Assert.Equal(
            [[3, 9], [27, 81], [243, 729], [2_187, 6_561], [19_683, 59_049], [177_147, 531_441], [98_415, 137_781]],
            count.Rounds.Take(7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Rule_6_1_the_bounds_are_0_and_3_when_position_3_holds_no_title(int total)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(total, TotalOf(result));
        Assert.Equal([[3, 9], [1, 2]], count.Rounds);
    }

    [Theory]
    [InlineData(LargestPosition)]
    [InlineData(20_000_000)]
    public async Task Rule_6_1_returns_14348907_when_that_position_holds_a_title(int total)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(LargestPosition, TotalOf(result));
        Assert.Equal(8, count.Rounds.Count);
        Assert.Equal([LargestPosition], count.Rounds[^1]);
    }

    [Fact]
    public async Task Rule_6_2_splits_the_bounds_into_three_equal_parts_until_one_position_is_left()
    {
        var count = new FakeTitleCountKoha { Total = 30 };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(30, TotalOf(result));
        Assert.Equal([[3, 9], [27, 81], [45, 63], [33, 39], [29, 31], [30]], count.Rounds);
    }

    [Theory]
    [InlineData(30, 6)]
    [InlineData(100, 8)]
    [InlineData(10_000, 14)]
    [InlineData(LargestPosition - 1, 23)]
    public async Task Rule_6_counts_in_about_as_many_rounds_as_the_brief_says(int total, int mostRounds)
    {
        var count = new FakeTitleCountKoha { Total = total };

        var result = await ExecuteAsync(count, "");

        Assert.Equal(total, TotalOf(result));
        Assert.InRange(count.Rounds.Count, 1, mostRounds);
    }

    [Fact]
    public async Task Rule_6_3_a_list_field_that_matches_no_entry_gives_0_without_a_title_read()
    {
        var lists = new FakeTitleKoha();
        var count = new FakeTitleCountKoha { Total = 50 };

        var result = await AdvancedAsync(lists, count, new TitleAdvancedSearchRequest { Publisher = "linking", Tag = "nothing", CopySource = "fair" });

        Assert.Equal(0, TotalOf(result));
        Assert.Equal(["searchList Publishers linking 1/100", "searchList Tags nothing 1/100"], lists.Calls);
        Assert.Empty(count.Positions);
    }

    [Fact]
    public async Task Rule_6_counts_an_advanced_search_with_the_entries_of_its_list_fields()
    {
        var lists = new FakeTitleKoha();
        var count = new FakeTitleCountKoha { Total = 12 };

        var result = await AdvancedAsync(lists, count, new TitleAdvancedSearchRequest { Publisher = "linking", Title = "Prince" });

        Assert.Equal(12, TotalOf(result));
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

        Assert.Equal(3, TotalOf(result));
        Assert.Empty(count.AdvancedSearches);
        Assert.All(count.Searches, search => Assert.True(search.MatchesEveryTitle));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(81)]
    [InlineData(63)]
    [InlineData(30)]
    public async Task Rule_6_4_a_failed_read_fails_the_count_after_its_round(int failingPosition)
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var count = new FakeTitleCountKoha { Total = 30, FailingPosition = failingPosition, Failure = failure };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(count, "prince"));

        Assert.Same(failure, thrown);
        Assert.Contains(failingPosition, count.Rounds[^1]);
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

        var result = await count.RunAsync(
            () => new CountTitlesUseCase(lists, count).ExecuteAsync(new CountTitlesRequest(text, advanced), Cancellation),
            Cancellation);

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

        Assert.Equal(2, TotalOf(result));
    }

    private static int TotalOf(ApplicationResult<TitleCountResponse> result)
    {
        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        return result.Value.Total;
    }

    private static Task<ApplicationResult<TitleCountResponse>> ExecuteAsync(FakeTitleCountKoha count, string text) =>
        count.RunAsync(
            () => new CountTitlesUseCase(new FakeTitleKoha(), count).ExecuteAsync(new CountTitlesRequest(text), Cancellation),
            Cancellation);

    private static Task<ApplicationResult<TitleCountResponse>> AdvancedAsync(
        FakeTitleKoha lists,
        FakeTitleCountKoha count,
        TitleAdvancedSearchRequest advanced) =>
        count.RunAsync(
            () => new CountTitlesUseCase(lists, count).ExecuteAsync(new CountTitlesRequest("", advanced), Cancellation),
            Cancellation);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
}
