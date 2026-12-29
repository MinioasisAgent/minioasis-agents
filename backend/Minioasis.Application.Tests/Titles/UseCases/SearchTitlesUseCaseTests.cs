using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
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
    /// <summary>The longest that a test waits for a search (TS-007).</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static readonly DateTimeOffset Modified = new(2026, 12, 10, 14, 5, 31, TimeSpan.FromHours(8));

    [Fact]
    public async Task Rule_5_returns_each_title_with_its_material_type_name_and_copy_count_in_the_order_of_the_gateway()
    {
        var koha = new FakeTitleKoha
        {
            MaterialTypes = [new("BK", "Book"), new("NONAME", null), new("EMPTY", "")],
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
                new("42", "The Little Prince", "Saint-Exupéry", "9780156012195", "Book", 2, 2, Modified, 0, null),
                new("41", "光之書", "羅智成", null, "NONAME", 0, 0, null, 0, null),
                new("40", null, null, null, "EMPTY", 1, 1, Modified, 0, null),
                new("39", "Gone", null, null, "OLD", 0, 0, Modified, 0, null),
                new TitleListEntryResponse("38", "Plain", null, null, null, 0, 0, null, 0, null),
            ],
            result.Value.Titles);
        Assert.Equal(["listReservedCopies", "listMaterialTypes", "searchTitles"], koha.Calls);
        var (search, page) = Assert.Single(koha.Searches);
        Assert.Equal([new TitleSearch.Word("prince", "prince", "prince")], search.Words);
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
                [Copy(1, 3, new DateOnly(2026, 11, 2)), Copy(2), Copy(3, 4, new DateOnly(2026, 12, 11)), Copy(4, 1, new DateOnly(2025, 1, 5))],
                Modified),
            new FoundTitle(FakeTitleKoha.Title(41), "U", null, null, null, Copies(2), Modified)));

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

    public static TheoryData<string, TitleCopy, bool> CopiesOfRule7 => new()
    {
        { "nothing excludes it", ReservationRecords.Copy(1010, checkedOut: false), true },
        { "lost", ReservationRecords.Copy(1010, lost: 1, checkedOut: false), false },
        { "withdrawn", ReservationRecords.Copy(1010, withdrawn: 1, checkedOut: false), false },
        { "not for loan", ReservationRecords.Copy(1010, notForLoan: 1, checkedOut: false), false },
        { "being ordered, a negative not for loan status", ReservationRecords.Copy(1010, notForLoan: -1, checkedOut: false), false },
        { "checked out", ReservationRecords.Copy(1010, checkedOut: true), false },
        { "named by a reservation", ReservationRecords.Copy(1020, checkedOut: false), false },
    };

    [Theory]
    [MemberData(nameof(CopiesOfRule7))]
    public async Task Rule_7_counts_a_copy_only_when_it_can_be_lent_is_not_checked_out_and_no_reservation_names_it(
        string name, TitleCopy copy, bool counts)
    {
        var koha = new FakeTitleKoha { ReservedCopies = new HashSet<int> { 1020 } };
        var onShelf = ReservationRecords.Copy(1011, checkedOut: false);
        koha.SearchResults.Enqueue(Titles(
            new FoundTitle(FakeTitleKoha.Title(42), "T", null, null, null, [Found(copy), Found(onShelf)], Modified)));

        var result = await ExecuteAsync(koha, "", 1, 20);

        var title = Assert.Single(result.Value!.Titles);
        Assert.True((2, counts ? 2 : 1) == (title.CopyCount, title.OnShelfCount), $"{name}: {title.OnShelfCount} on the shelf");
    }

    [Fact]
    public async Task Rule_7_reads_the_reserved_copies_once_for_a_page_of_several_titles_and_a_title_without_copies_has_0()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(
            Title(9),
            new FoundTitle(FakeTitleKoha.Title(8), "No copies", null, null, null, [], Modified)));
        koha.SearchResults.Enqueue(Titles(Title(7)));

        var result = await ExecuteAsync(koha, "", 1, 2);

        Assert.Equal([1, 0], result.Value!.Titles.Select(title => title.OnShelfCount));
        Assert.Single(koha.Calls, "listReservedCopies");
    }

    [Fact]
    public async Task Rule_7_reads_the_reserved_copies_without_waiting_for_the_titles()
    {
        // The read of the titles ends only after the read of the reserved copies was requested.
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var koha = new FakeTitleKoha
        {
            BeforeSearchAnswer = _ => requested.Task,
            BeforeReservedCopiesAnswer = _ =>
            {
                requested.SetResult();
                return Task.CompletedTask;
            },
        };
        koha.SearchResults.Enqueue(Titles(Title(9)));

        var result = await ExecuteAsync(koha, "", 1, 20).WaitAsync(Limit, TestContext.Current.CancellationToken);

        Assert.Equal(1, Assert.Single(result.Value!.Titles).OnShelfCount);
    }

    [Fact]
    public async Task Rule_7_reads_the_titles_without_waiting_for_the_reserved_copies()
    {
        // The read of the reserved copies ends only after the read of the titles was requested.
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var koha = new FakeTitleKoha
        {
            BeforeReservedCopiesAnswer = _ => requested.Task,
            BeforeSearchAnswer = _ =>
            {
                requested.SetResult();
                return Task.CompletedTask;
            },
        };
        koha.SearchResults.Enqueue(Titles(Title(9)));

        var result = await ExecuteAsync(koha, "", 1, 20).WaitAsync(Limit, TestContext.Current.CancellationToken);

        Assert.Equal(1, Assert.Single(result.Value!.Titles).OnShelfCount);
    }

    [Fact]
    public async Task Rule_7_a_failed_read_of_the_reserved_copies_fails_the_search()
    {
        var failure = KohaFailure.Unavailable();
        var koha = new FakeTitleKoha { Failures = { ["listReservedCopies"] = failure } };
        koha.SearchResults.Enqueue(Titles(Title(9)));

        Assert.Same(failure, await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha, "", 1, 20)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_read_of_the_page_or_of_the_first_title_after_it_fails_the_search(bool pageIsRead)
    {
        var failure = KohaFailure.Unavailable();
        var koha = new FakeTitleKoha { Failures = { ["searchTitles"] = failure } };
        if (pageIsRead)
        {
            koha.SearchResults.Enqueue(Titles(Title(9)));
        }

        Assert.Same(failure, await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha, "", 1, 1)));
        Assert.Equal(pageIsRead ? 2 : 1, koha.Searches.Count);
    }

    [Fact]
    public async Task When_the_titles_fail_the_search_waits_for_the_reserved_copies_so_that_their_failure_is_observed()
    {
        var titlesFailure = KohaFailure.Unavailable();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var koha = new FakeTitleKoha
        {
            BeforeReservedCopiesAnswer = _ => release.Task,
            Failures = { ["searchTitles"] = titlesFailure, ["listReservedCopies"] = KohaFailure.Unavailable() },
        };

        var search = ExecuteAsync(koha, "", 1, 20);

        // The fake fails the titles at once, so a search that did not wait would have ended here.
        Assert.False(search.IsCompleted);
        release.SetResult();
        Assert.Same(
            titlesFailure,
            await Assert.ThrowsAsync<KohaFailedException>(() => search.WaitAsync(Limit, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Cancellation_by_the_caller_stops_both_reads_and_leaves_the_search_as_cancellation()
    {
        using var caller = new CancellationTokenSource();
        var koha = new FakeTitleKoha
        {
            BeforeSearchAnswer = token => Task.Delay(Timeout.Infinite, token),
            BeforeReservedCopiesAnswer = token => Task.Delay(Timeout.Infinite, token),
        };

        var search = UseCase(koha).ExecuteAsync(new SearchTitlesRequest("", 1, 20), caller.Token);
        Assert.False(search.IsCompleted);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search.WaitAsync(Limit, TestContext.Current.CancellationToken));
        Assert.True(search.IsCanceled);
    }

    [Fact]
    public async Task A_search_without_the_shelf_count_reads_no_reservations()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9)));

        var result = await UseCase(koha).ExecuteAsync(new SearchTitlesRequest("", 1, 20), countOnShelf: false, TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(result.Value!.Titles).OnShelfCount);
        Assert.Equal(["listMaterialTypes", "searchTitles"], koha.Calls);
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
        { null, 1, 20, "invalid_request" },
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

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rules_1_and_2_accept_the_limits()
    {
        var koha = new FakeTitleKoha();

        var result = await ExecuteAsync(koha, $" {new string('a', 100)} ", 1, 100);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Fact]
    public async Task Rule_025_4_an_advanced_search_reads_its_page_and_the_first_title_of_the_next_page_with_the_same_search()
    {
        var koha = new FakeTitleKoha();
        koha.SearchResults.Enqueue(Titles(Title(9), Title(8)));
        koha.SearchResults.Enqueue(Titles(Title(3)));

        var result = await UseCase(koha).ExecuteAsync(
            new SearchTitlesRequest("", 3, 2, new TitleAdvancedSearchRequest { CopyBarcode = "000123", CopyStatus = "lost" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.Value!.HasMore);
        Assert.Equal(["9", "8"], result.Value.Titles.Select(title => title.Id));
        Assert.Equal(["listReservedCopies", "listMaterialTypes", "searchTitlesAdvanced", "searchTitlesAdvanced"], koha.Calls);
        Assert.Empty(koha.Searches);
        Assert.Equal([(3, 2), (7, 1)], koha.AdvancedSearches.Select(call => (call.Page.Number, call.Page.Size)));
        Assert.Same(koha.AdvancedSearches[0].Search, koha.AdvancedSearches[1].Search);
        Assert.Equal(CopyStatusFilter.Lost, koha.AdvancedSearches[0].Search.CopyStatus);
    }

    [Fact]
    public async Task An_advanced_search_with_no_field_filled_lists_every_title_as_an_empty_text_does()
    {
        var koha = new FakeTitleKoha();

        var result = await UseCase(koha).ExecuteAsync(
            new SearchTitlesRequest(" ", 1, 20, new TitleAdvancedSearchRequest { Title = " ", CopyStatus = null }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(koha.AdvancedSearches);
        Assert.True(Assert.Single(koha.Searches).Search.MatchesEveryTitle);
    }

    [Fact]
    public async Task Rule_050_4_an_advanced_search_with_only_a_language_searches_the_titles_by_that_language()
    {
        var koha = new FakeTitleKoha();

        var result = await AdvancedAsync(koha, new TitleAdvancedSearchRequest { LanguageId = "may" });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Empty(koha.Searches);
        Assert.Equal("may", Assert.Single(koha.AdvancedSearches).Search.LanguageId);
    }

    public static TheoryData<string, string, TitleAdvancedSearchRequest, string> RefusedAdvancedSearches => new()
    {
        { "advanced with a text", "prince", new TitleAdvancedSearchRequest { Title = "Prince" }, "invalid_request" },
        { "a copy status outside the contract", "", new TitleAdvancedSearchRequest { CopyStatus = "reserved" }, "invalid_request" },
        { "a date that is not YYYY-MM-DD", "", new TitleAdvancedSearchRequest { DateAddedFrom = "20261201" }, "invalid_request" },
        { "a text of 101 characters", "", new TitleAdvancedSearchRequest { Publisher = new string('a', 101) }, "titles.invalid_search" },
        { "a tag of 101 characters", "", new TitleAdvancedSearchRequest { Tag = new string('a', 101) }, "titles.invalid_search" },
        { "a language outside the three", "", new TitleAdvancedSearchRequest { LanguageId = "jpn" }, "titles.invalid_search" },
        { "dates reversed", "", new TitleAdvancedSearchRequest { DateAddedFrom = "2026-12-02", DateAddedTo = "2026-12-01" }, "titles.invalid_date_range" },
    };

    [Theory]
    [MemberData(nameof(RefusedAdvancedSearches))]
    public async Task Refuses_each_advanced_search_of_the_error_table_without_reading_koha(
        string name, string text, TitleAdvancedSearchRequest advanced, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await UseCase(koha).ExecuteAsync(
            new SearchTitlesRequest(text, 1, 20, advanced),
            TestContext.Current.CancellationToken);

        Assert.True(code == result.Error?.Definition.Code, name);
        Assert.Empty(koha.Calls);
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
                "listReservedCopies",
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

    private static Task<ApplicationResult<TitleSearchResponse>> AdvancedAsync(FakeTitleKoha koha, TitleAdvancedSearchRequest advanced) =>
        UseCase(koha).ExecuteAsync(new SearchTitlesRequest("", 1, 20, advanced), TestContext.Current.CancellationToken);

    private static FoundTitle Title(int id) => new(FakeTitleKoha.Title(id), $"T{id}", null, null, "BK", Copies(1), Modified);

    /// <summary>Copies on the shelf that were never checked out.</summary>
    private static FoundCopy[] Copies(int count) => [.. Enumerable.Range(1, count).Select(itemId => Copy(itemId))];

    private static FoundCopy Copy(int itemId, int checkouts = 0, DateOnly? lastCheckout = null) =>
        new(ReservationRecords.Copy(itemId, checkedOut: false), new CheckoutSummary(checkouts, lastCheckout));

    private static FoundCopy Found(TitleCopy copy) => new(copy, new CheckoutSummary(0, null));

    private static SearchTitlesUseCase UseCase(FakeTitleKoha koha) => new(koha, koha, koha, koha);

    private static IReadOnlyList<FoundTitle> Titles(params FoundTitle[] titles) => titles;

    private static Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(FakeTitleKoha koha, string? text, int page, int pageSize) =>
        UseCase(koha).ExecuteAsync(new SearchTitlesRequest(text, page, pageSize), TestContext.Current.CancellationToken);
}
