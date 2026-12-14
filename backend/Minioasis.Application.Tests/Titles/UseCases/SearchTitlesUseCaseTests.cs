using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>searchTitles</c>, briefs 010 and 027, part 3.</summary>
public sealed class SearchTitlesUseCaseTests
{
    private static readonly DateTimeOffset Modified = new(2026, 12, 10, 14, 5, 31, TimeSpan.FromHours(8));

    [Fact]
    public async Task Rule_5_returns_each_title_with_its_material_type_name_and_copy_count_in_the_order_of_the_gateway()
    {
        var koha = new FakeTitleKoha
        {
            MaterialTypes = ListGatewayResult<CatalogueValue>.Listed([new("BK", "Book"), new("NONAME", null), new("EMPTY", "")]),
        };
        koha.SearchResults.Enqueue(Titles(
            new FoundTitle(FakeTitleKoha.Title(42), "The Little Prince", "Saint-Exupéry", "9780156012195", "BK", Copies(2), Modified),
            new FoundTitle(FakeTitleKoha.Title(41), "光之書", "羅智成", null, "NONAME", [], null),
            new FoundTitle(FakeTitleKoha.Title(40), null, null, null, "EMPTY", Copies(1), Modified),
            new FoundTitle(FakeTitleKoha.Title(39), "Gone", null, null, "OLD", [], Modified),
            new FoundTitle(FakeTitleKoha.Title(38), "Plain", null, null, null, [], null)));

        var result = await ExecuteAsync(koha, "  prince ", 1, 20);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.False(result.Value.HasMore);
        Assert.Equal(
            [
                new("42", "The Little Prince", "Saint-Exupéry", "9780156012195", "Book", 2, Modified, 0, null),
                new("41", "光之書", "羅智成", null, "NONAME", 0, null, 0, null),
                new("40", null, null, null, "EMPTY", 1, Modified, 0, null),
                new("39", "Gone", null, null, "OLD", 0, Modified, 0, null),
                new TitleListEntryResponse("38", "Plain", null, null, null, 0, null, 0, null),
            ],
            result.Value.Titles);
        Assert.Equal(["listMaterialTypes", "searchTitles"], koha.Calls);
        var (search, page) = Assert.Single(koha.Searches);
        Assert.Equal([new TitleSearchWord("prince", "prince")], search.Words);
        Assert.Equal((1, 20), (page.Number, page.Size));
    }

    [Fact]
    public async Task Rule_027_3_each_title_has_the_sum_of_its_copies_checkouts_and_their_latest_last_checkout()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(
            new FoundTitle(
                FakeTitleKoha.Title(42),
                "T",
                null,
                null,
                null,
                [new(3, new DateOnly(2026, 11, 2)), new(0, null), new(4, new DateOnly(2026, 12, 11)), new(1, new DateOnly(2025, 1, 5))],
                Modified),
            new FoundTitle(FakeTitleKoha.Title(41), "U", null, null, null, [new(0, null), new(0, null)], Modified)));

        var result = await ExecuteAsync(koha, "", 1, 20);

        Assert.Equal(
            [(4, 8, new DateOnly(2026, 12, 11)), (2, 0, (DateOnly?)null)],
            result.Value!.Titles.Select(title => (title.CopyCount, title.CheckoutCount, title.LastCheckout)));
    }

    [Fact]
    public async Task Rule_027_4_each_title_keeps_the_offset_of_its_last_modified_time()
    {
        var koha = new FakeTitleKoha();
        var utc = new DateTimeOffset(2026, 12, 10, 6, 5, 31, TimeSpan.Zero);
        koha.SearchResults.Enqueue(Titles(
            new FoundTitle(FakeTitleKoha.Title(42), "T", null, null, null, [], Modified),
            new FoundTitle(FakeTitleKoha.Title(41), "U", null, null, null, [], utc)));

        var result = await ExecuteAsync(koha, "", 1, 20);

        Assert.Equal(
            [TimeSpan.FromHours(8), TimeSpan.Zero],
            result.Value!.Titles.Select(title => title.LastModified!.Value.Offset));
        Assert.Equal([Modified, utc], result.Value.Titles.Select(title => title.LastModified!.Value));
    }

    [Fact]
    public async Task Rule_4_a_page_with_fewer_titles_than_the_page_size_has_no_more_and_reads_nothing_else()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9), Title(8)));

        var result = await ExecuteAsync(koha, "", 3, 3);

        Assert.False(result.Value!.HasMore);
        Assert.Single(koha.Searches);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rule_4_a_full_page_reads_the_first_title_of_the_next_page_and_has_more_when_there_is_one(bool following)
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9), Title(8), Title(7)));
        koha.SearchResults.Enqueue(following ? Titles(Title(3)) : Titles());

        var result = await ExecuteAsync(koha, "tan", 2, 3);

        Assert.Equal(following, result.Value!.HasMore);
        Assert.Equal(["9", "8", "7"], result.Value.Titles.Select(title => title.Id));
        Assert.Equal([(2, 3), (7, 1)], koha.Searches.Select(call => (call.Page.Number, call.Page.Size)));
        Assert.Same(koha.Searches[0].Search, koha.Searches[1].Search);
    }

    [Fact]
    public async Task Rule_4_no_title_can_follow_a_position_past_the_largest_title_number()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(1)));

        var result = await ExecuteAsync(koha, "", int.MaxValue, 1);

        Assert.False(result.Value!.HasMore);
        Assert.Single(koha.Searches);
    }

    public static TheoryData<string?, int, int, string> InvalidRequests => new()
    {
        { null, 1, 20, "titles.invalid_request" },
        { new string('a', 101), 1, 20, "titles.invalid_search" },
        { new string('a', 101), 0, 0, "titles.invalid_search" },
        { "tan", 0, 20, "titles.invalid_page" },
        { "tan", -1, 20, "titles.invalid_page" },
        { "tan", 1, 0, "titles.invalid_page" },
        { "tan", 1, 101, "titles.invalid_page" },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Rules_1_and_2_refuse_an_invalid_request_without_reading_koha(string? text, int page, int pageSize, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await ExecuteAsync(koha, text, page, pageSize);

        Assert.Equal((code, TitleOperationNames.Search), (result.Error?.Definition.Code, result.Error?.Operation));
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rules_1_and_2_accept_the_limits()
    {
        var koha = new FakeTitleKoha();

        var result = await ExecuteAsync(koha, $" {new string('a', 100)} ", 1, 100);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failure_to_read_the_material_types_returns_its_error_and_searches_nothing(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Failed(outcome) };

        var result = await ExecuteAsync(koha, "tan", 1, 20);

        Assert.Equal((code, TitleOperationNames.Search), (result.Error?.Definition.Code, result.Error?.Operation));
        Assert.Empty(koha.Searches);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failure_to_read_the_page_returns_its_error(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(ListGatewayResult<FoundTitle>.Failed(outcome));

        var result = await ExecuteAsync(koha, "tan", 1, 20);

        Assert.Equal((code, TitleOperationNames.Search), (result.Error?.Definition.Code, result.Error?.Operation));
        Assert.Single(koha.Searches);
    }

    [Fact]
    public async Task A_failure_to_read_the_first_title_of_the_next_page_returns_its_error_and_no_titles()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9)));
        koha.SearchResults.Enqueue(ListGatewayResult<FoundTitle>.Failed(ListOutcome.Unavailable));

        var result = await ExecuteAsync(koha, "tan", 1, 1);

        Assert.Equal(("koha.unavailable", TitleOperationNames.Search), (result.Error?.Definition.Code, result.Error?.Operation));
        Assert.Equal(2, koha.Searches.Count);
    }

    [Fact]
    public async Task Rule_025_4_an_advanced_search_reads_its_page_and_the_first_title_of_the_next_page_with_the_same_search()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9), Title(8)));
        koha.SearchResults.Enqueue(Titles(Title(3)));

        var result = await new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(
            new SearchTitlesRequest("", 3, 2, new TitleAdvancedSearchRequest { CopyBarcode = "000123", CopyStatus = "lost" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.Value!.HasMore);
        Assert.Equal(["9", "8"], result.Value.Titles.Select(title => title.Id));
        Assert.Equal(["listMaterialTypes", "searchTitlesAdvanced", "searchTitlesAdvanced"], koha.Calls);
        Assert.Empty(koha.Searches);
        Assert.Equal([(3, 2), (7, 1)], koha.AdvancedSearches.Select(call => (call.Page.Number, call.Page.Size)));
        Assert.Same(koha.AdvancedSearches[0].Search, koha.AdvancedSearches[1].Search);
        Assert.Equal(CopyStatusFilter.Lost, koha.AdvancedSearches[0].Search.CopyStatus);
    }

    [Fact]
    public async Task An_advanced_search_with_no_field_filled_lists_every_title_as_an_empty_text_does()
    {
        var koha = new FakeTitleKoha();

        var result = await new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(
            new SearchTitlesRequest(" ", 1, 20, new TitleAdvancedSearchRequest { Title = " ", CopyStatus = null }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(koha.AdvancedSearches);
        Assert.True(Assert.Single(koha.Searches).Search.MatchesEveryTitle);
    }

    public static TheoryData<string, string, TitleAdvancedSearchRequest, string> RefusedAdvancedSearches => new()
    {
        { "advanced with a text", "prince", new TitleAdvancedSearchRequest { Title = "Prince" }, "titles.invalid_request" },
        { "a copy status outside the contract", "", new TitleAdvancedSearchRequest { CopyStatus = "reserved" }, "titles.invalid_request" },
        { "a date that is not YYYY-MM-DD", "", new TitleAdvancedSearchRequest { DateAddedFrom = "20261201" }, "titles.invalid_request" },
        { "a text of 101 characters", "", new TitleAdvancedSearchRequest { Publisher = new string('a', 101) }, "titles.invalid_search" },
        { "a tag of 101 characters", "", new TitleAdvancedSearchRequest { Tag = new string('a', 101) }, "titles.invalid_search" },
        { "dates reversed", "", new TitleAdvancedSearchRequest { DateAddedFrom = "2026-12-02", DateAddedTo = "2026-12-01" }, "titles.invalid_date_range" },
    };

    [Theory]
    [MemberData(nameof(RefusedAdvancedSearches))]
    public async Task Refuses_each_advanced_search_of_the_error_table_without_reading_koha(
        string name, string text, TitleAdvancedSearchRequest advanced, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(
            new SearchTitlesRequest(text, 1, 20, advanced),
            TestContext.Current.CancellationToken);

        Assert.True(code == result.Error?.Definition.Code, name);
        Assert.Equal("titles.search", result.Error!.Operation);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failure_to_read_an_advanced_search_returns_its_error(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(ListGatewayResult<FoundTitle>.Failed(outcome));

        var result = await new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(
            new SearchTitlesRequest("", 1, 20, new TitleAdvancedSearchRequest { Author = "Lat" }),
            TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
    }

    [Fact]
    public async Task Brief_032_each_filled_list_field_searches_its_list_for_100_entries_then_the_titles_by_their_numbers()
    {
        var koha = new FakeTitleKoha();

        var result = await AdvancedAsync(koha, new TitleAdvancedSearchRequest
        {
            Publisher = "linking",
            Series = "poets  little",
            Tag = "o",
            CopySource = "FAIR",
            Title = "Prince",
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(
            [
                "searchList Publishers linking 1/100",
                "searchList Series poets little 1/100",
                "searchList Tags o 1/100",
                "searchList Sources FAIR 1/100",
                "listMaterialTypes",
                "searchTitlesAdvanced",
            ],
            koha.Calls);
        var search = Assert.Single(koha.AdvancedSearches).Search;
        Assert.Equal(
            [
                (TitleListField.Publisher, "5"),
                (TitleListField.Series, "32"),
                (TitleListField.Tag, "41"),
                (TitleListField.CopySource, "8"),
            ],
            search.ListEntries.Select(list => (list.Field, string.Join(',', list.EntryIds))));
        Assert.Equal(TitleTextField.Title, Assert.Single(search.Texts).Field);
    }

    [Fact]
    public async Task Brief_032_a_list_field_that_matches_no_entry_gives_no_titles_without_the_title_search()
    {
        var koha = new FakeTitleKoha();

        var result = await AdvancedAsync(koha, new TitleAdvancedSearchRequest { Publisher = "linking", Tag = "nothing", CopySource = "fair" });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.False(result.Value.HasMore);
        Assert.Empty(result.Value.Titles);
        Assert.Equal(["searchList Publishers linking 1/100", "searchList Tags nothing 1/100"], koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Brief_032_a_failed_search_of_a_list_returns_its_error_without_the_title_search(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = outcome };

        var result = await AdvancedAsync(koha, new TitleAdvancedSearchRequest { Series = "poets" });

        Assert.Equal((code, TitleOperationNames.Search), (result.Error?.Definition.Code, result.Error?.Operation));
        Assert.Equal(["searchList Series poets 1/100"], koha.Calls);
    }

    private static Task<ApplicationResult<TitleSearchResponse>> AdvancedAsync(FakeTitleKoha koha, TitleAdvancedSearchRequest advanced) =>
        new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(new SearchTitlesRequest("", 1, 20, advanced), TestContext.Current.CancellationToken);

    private static FoundTitle Title(int id) => new(FakeTitleKoha.Title(id), $"T{id}", null, null, "BK", Copies(1), Modified);

    private static CheckoutSummary[] Copies(int count) => [.. Enumerable.Repeat(new CheckoutSummary(0, null), count)];

    private static ListGatewayResult<FoundTitle> Titles(params FoundTitle[] titles) => ListGatewayResult<FoundTitle>.Listed(titles);

    private static Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(FakeTitleKoha koha, string? text, int page, int pageSize) =>
        new SearchTitlesUseCase(koha, koha, koha).ExecuteAsync(new SearchTitlesRequest(text, page, pageSize), TestContext.Current.CancellationToken);
}
