using Minioasis.Application.History.Errors;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.History.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.History.TestDoubles.FakeHistoryGateway;

namespace Minioasis.Application.Tests.History.UseCases;

public sealed class SearchHistoryUseCaseTests
{
    private static readonly TimeZoneInfo KualaLumpur = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur");

    [Fact]
    public async Task Asks_koha_for_the_page_of_every_event_and_returns_its_total_and_its_events_in_kohas_order()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(57,
            [
                new LoggedEvent(At("2026-12-13T15:02:11+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51),
                new LoggedEvent(At("2026-12-13T14:40:00+08:00"), HistoryEventKind.TitleRemoved, RemovedTitle: "Old Atlas"),
            ]),
        };
        koha.Copies.Add(new HistoryCopy(7, "B000123", 42));
        koha.Titles.Add(new HistoryTitle(42, "The Little Prince"));
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 3, 25));

        Assert.True(result.IsSuccess);
        AssertQuery(koha, [], HistoryOrder.NewestFirst, null, null);
        Assert.Equal((3, 25), (koha.LastPage!.Number, koha.LastPage.Size));
        Assert.Equal(57, result.Value.Total);
        Assert.Equal(
            [
                new HistoryEventResponse(At("2026-12-13T15:02:11+08:00"), HistoryEventKind.Returned, "42", "The Little Prince", "B000123", new HistoryPatronResponse("51", "123", "Mei Ling Tan")),
                new HistoryEventResponse(At("2026-12-13T14:40:00+08:00"), HistoryEventKind.TitleRemoved, null, "Old Atlas", null, null),
            ],
            result.Value.Events);
        Assert.Equal(TimeSpan.FromHours(8), result.Value.Events[0].At.Offset);
    }

    public static TheoryData<string, HistoryEventFilter> Events => new()
    {
        { "checkedOut", HistoryEventFilter.CheckedOut },
        { "returned", HistoryEventFilter.Returned },
        { "renewed", HistoryEventFilter.Renewed },
        { "titleAdded", HistoryEventFilter.TitleAdded },
        { "copyAdded", HistoryEventFilter.CopyAdded },
        { "lostOrFound", HistoryEventFilter.LostOrFound },
        { "withdrawnOrPutBack", HistoryEventFilter.WithdrawnOrPutBack },
        { "copyRemoved", HistoryEventFilter.CopyRemoved },
        { "titleRemoved", HistoryEventFilter.TitleRemoved },
    };

    [Theory]
    [MemberData(nameof(Events))]
    public async Task Step_034_4_each_event_of_the_filter_reaches_koha(string chosen, HistoryEventFilter expected)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([chosen], "newestFirst", null, null, null, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal([expected], koha.LastQuery!.Events);
    }

    /// <summary>The nine values of <c>events</c> in the contract.</summary>
    private static readonly string[] AllEvents =
        ["checkedOut", "returned", "renewed", "titleAdded", "copyAdded", "lostOrFound", "withdrawnOrPutBack", "copyRemoved", "titleRemoved"];

    [Fact]
    public async Task Parts_035_3_and_055_3_several_events_reach_koha_together_and_all_nine_are_accepted()
    {
        var two = new FakeHistoryGateway();
        var nine = new FakeHistoryGateway();

        var twoResult = await ExecuteAsync(two, new SearchHistoryRequest(["returned", "checkedOut"], "newestFirst", null, null, null, 1, 20));
        var nineResult = await ExecuteAsync(nine, new SearchHistoryRequest(AllEvents, "newestFirst", null, null, null, 1, 20));

        Assert.True(twoResult.IsSuccess);
        Assert.Equal([HistoryEventFilter.CheckedOut, HistoryEventFilter.Returned], two.LastQuery!.Events);
        Assert.True(nineResult.IsSuccess);
        Assert.Equal(Enum.GetValues<HistoryEventFilter>(), nine.LastQuery!.Events);
    }

    [Fact]
    public async Task Rule_035_1_a_repeated_event_counts_once_and_the_answer_is_the_same_as_with_it_once()
    {
        var once = WithOneReturn();
        var repeated = WithOneReturn();

        var onceResult = await ExecuteAsync(once, new SearchHistoryRequest(["returned", "renewed"], "newestFirst", null, null, null, 1, 20));
        var repeatedResult = await ExecuteAsync(
            repeated,
            new SearchHistoryRequest(["returned", "renewed", "returned", "renewed", "returned"], "newestFirst", null, null, null, 1, 20));

        Assert.Equal([HistoryEventFilter.Returned, HistoryEventFilter.Renewed], repeated.LastQuery!.Events);
        Assert.Equal(once.LastQuery!.Events, repeated.LastQuery.Events);
        Assert.Equal(onceResult.Value!.Total, repeatedResult.Value!.Total);
        Assert.Equal(onceResult.Value.Events, repeatedResult.Value.Events);
    }

    [Theory]
    [InlineData("newestFirst", HistoryOrder.NewestFirst)]
    [InlineData("oldestFirst", HistoryOrder.OldestFirst)]
    public async Task Rule_035_2_the_chosen_order_reaches_koha_with_the_same_events_and_dates(string chosen, HistoryOrder expected)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["returned"], chosen, "2026-12-01", "2026-12-13", null, 2, 20));

        Assert.True(result.IsSuccess);
        AssertQuery(
            koha,
            [HistoryEventFilter.Returned],
            expected,
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(8)),
            new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8)));
        Assert.Equal((2, 20), (koha.LastPage!.Number, koha.LastPage.Size));
    }

    [Fact]
    public async Task Rule_035_2_oldest_first_keeps_kohas_order_and_total()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(31,
            [
                new LoggedEvent(At("2026-12-13T14:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7),
                new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Returned, CopyNumber: 7),
            ]),
        };

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "oldestFirst", null, null, null, 1, 20));

        Assert.Equal(31, result.Value!.Total);
        Assert.Equal([HistoryEventKind.CheckedOut, HistoryEventKind.Returned], result.Value.Events.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task Rule_034_2_each_date_is_a_whole_day_in_the_library_time_zone()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "2026-12-01", "2026-12-13", null, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery!.Since);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery.Before);
        Assert.Equal(TimeSpan.FromHours(8), koha.LastQuery.Since!.Value.Offset);
    }

    [Theory]
    [InlineData("2026-12-13", null)]
    [InlineData(null, "2026-12-13")]
    [InlineData("2026-12-13", "2026-12-13")]
    public async Task Rule_034_2_one_date_alone_and_the_same_day_twice_are_accepted(string? from, string? to)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["returned"], "newestFirst", from, to, null, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal(from is null ? null : new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery!.Since);
        Assert.Equal(to is null ? null : new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery.Before);
    }

    [Fact]
    public async Task Rule_034_2_the_first_and_the_last_day_that_a_date_can_name_set_no_bound()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "0001-01-01", "9999-12-31", null, 1, 20));

        Assert.True(result.IsSuccess);
        AssertQuery(koha, [], HistoryOrder.NewestFirst, null, null);
    }

    [Fact]
    public async Task Rule_034_2_a_from_date_after_the_to_date_is_refused_without_calling_koha()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "2026-12-14", "2026-12-13", null, 1, 20));

        AssertError(result, HistoryErrorDefinitions.InvalidDateRange);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(-1, 20)]
    public async Task Rule_034_1_an_invalid_page_is_refused_without_calling_koha(int page, int pageSize)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, page, pageSize));

        AssertError(result, HistoryErrorDefinitions.InvalidPage);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    public async Task Rule_034_1_the_page_sizes_at_the_limits_are_accepted(int page, int pageSize)
    {
        var result = await ExecuteAsync(new FakeHistoryGateway(), new SearchHistoryRequest([], "newestFirst", null, null, null, page, pageSize));

        Assert.True(result.IsSuccess);
    }

    public static TheoryData<string, SearchHistoryRequest> InvalidRequests => new()
    {
        { "unknown event", new SearchHistoryRequest(["markedLost"], "newestFirst", null, null, null, 1, 20) },
        { "event in another case", new SearchHistoryRequest(["CheckedOut"], "newestFirst", null, null, null, 1, 20) },
        { "empty event", new SearchHistoryRequest([string.Empty], "newestFirst", null, null, null, 1, 20) },
        { "unknown event after a known one", new SearchHistoryRequest(["returned", "renewal"], "newestFirst", null, null, null, 1, 20) },
        { "nine events", new SearchHistoryRequest([.. AllEvents, "returned"], "newestFirst", null, null, null, 1, 20) },
        { "ten times the same event", new SearchHistoryRequest([.. Enumerable.Repeat("returned", 10)], "newestFirst", null, null, null, 1, 20) },
        { "unknown order", new SearchHistoryRequest([], "newest", null, null, null, 1, 20) },
        { "order in another case", new SearchHistoryRequest([], "OldestFirst", null, null, null, 1, 20) },
        { "empty order", new SearchHistoryRequest([], string.Empty, null, null, null, 1, 20) },
        { "from not a date", new SearchHistoryRequest([], "newestFirst", "13/12/2026", null, null, 1, 20) },
        { "to with a time", new SearchHistoryRequest([], "newestFirst", null, "2026-12-13T00:00:00", null, 1, 20) },
        { "impossible date", new SearchHistoryRequest([], "newestFirst", "2026-02-30", null, null, 1, 20) },
        { "malformed date and invalid page", new SearchHistoryRequest([], "newestFirst", "x", null, null, 0, 0) },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task An_invalid_request_is_refused_without_calling_koha(string name, SearchHistoryRequest request)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, request);

        Assert.True(result.Error?.Definition == RequestErrorDefinitions.InvalidRequest, name);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_034_4_a_removed_copy_has_the_barcode_of_its_removal_and_the_title_that_koha_still_holds()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(2,
            [
                new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.CopyRemoved, CopyNumber: 7, TitleNumber: 42, RemovedBarcode: "B7"),
                new LoggedEvent(At("2026-12-13T14:00:00+08:00"), HistoryEventKind.CopyRemoved, CopyNumber: 8, TitleNumber: 43, RemovedBarcode: "B8"),
            ]),
        };
        koha.Copies.Add(new HistoryCopy(7, "STALE", 99));
        koha.Titles.Add(new HistoryTitle(42, "The Little Prince"));

        var result = await ExecuteAsync(koha);

        Assert.Equal(
            [("42", "The Little Prince", "B7"), (null, null, "B8")],
            result.Value!.Events.Select(entry => (entry.TitleId, entry.Title, entry.Barcode)));
        Assert.DoesNotContain("copies", koha.Calls);
        Assert.Equal([42, 43], koha.Asked["titles"]);
    }

    [Fact]
    public async Task Rule_034_4_a_removed_title_has_the_title_of_its_removal_and_no_title_id()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(1,
                [new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.TitleRemoved, RemovedTitle: "Old Atlas")]),
        };

        var result = await ExecuteAsync(koha);

        var entry = Assert.Single(result.Value!.Events);
        Assert.Equal(((string?)null, "Old Atlas", (string?)null, (HistoryPatronResponse?)null), (entry.TitleId, entry.Title, entry.Barcode, entry.Patron));
        Assert.Equal(["log"], koha.Calls);
    }

    [Fact]
    public async Task Rule_034_4_every_other_title_and_barcode_comes_from_the_copy_and_the_title_that_koha_still_holds()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(6,
            [
                new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.MarkedFound, CopyNumber: 7),
                new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.MarkedLost, CopyNumber: 7),
                new LoggedEvent(At("2026-12-13T14:00:00+08:00"), HistoryEventKind.CopyAdded, CopyNumber: 7),
                new LoggedEvent(At("2026-12-13T13:00:00+08:00"), HistoryEventKind.TitleAdded, TitleNumber: 42),
                new LoggedEvent(At("2026-12-13T12:00:00+08:00"), HistoryEventKind.CopyAdded, CopyNumber: 8),
                new LoggedEvent(At("2026-12-13T11:00:00+08:00"), HistoryEventKind.TitleAdded, TitleNumber: 43),
            ]),
        };
        koha.Copies.Add(new HistoryCopy(7, "B7", 42));
        koha.Titles.Add(new HistoryTitle(42, "The Little Prince"));

        var result = await ExecuteAsync(koha);

        Assert.Equal(
            [
                ("42", "The Little Prince", "B7"),
                ("42", "The Little Prince", "B7"),
                ("42", "The Little Prince", "B7"),
                ("42", "The Little Prince", null),
                (null, null, null),
                (null, null, null),
            ],
            result.Value!.Events.Select(entry => (entry.TitleId, entry.Title, entry.Barcode)));
        Assert.Equal([7, 8], koha.Asked["copies"]);
        Assert.Equal([42, 43], koha.Asked["titles"]);
        Assert.Equal(["log", "copies", "titles"], koha.Calls);
    }

    [Fact]
    public async Task Each_record_is_read_once_for_the_page_with_one_read_for_each_kind()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(3,
            [
                new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51),
                new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Renewed, CopyNumber: 7, PatronNumber: 51),
                new LoggedEvent(At("2026-12-13T14:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51),
            ]),
        };
        koha.Copies.Add(new HistoryCopy(7, "B7", 42));

        await ExecuteAsync(koha);

        Assert.Equal(["log", "copies", "titles", "patrons"], koha.Calls);
        Assert.Equal([7], koha.Asked["copies"]);
        Assert.Equal([42], koha.Asked["titles"]);
        Assert.Equal([51], koha.Asked["patrons"]);
    }

    [Theory]
    [InlineData("Mei Ling", "Tan", "Mei Ling Tan")]
    [InlineData(null, "Tan", "Tan")]
    [InlineData("Mei Ling", null, "Mei Ling")]
    [InlineData("  ", "Tan", "Tan")]
    [InlineData(null, null, null)]
    public async Task Rule_049_4_the_patron_is_named_first_name_space_last_name_or_the_part_that_koha_holds(
        string? firstName,
        string? lastName,
        string? expected)
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(1,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51)]),
        };
        koha.Patrons.Add(new HistoryPerson(51, null, firstName, lastName));

        var result = await ExecuteAsync(koha);

        Assert.Equal(new HistoryPatronResponse("51", null, expected), Assert.Single(result.Value!.Events).Patron);
    }

    public static TheoryData<string> CardNumbersOfOnePatron => ["123", "0123", "00123", " 0123 ", "\t123\n"];

    [Theory]
    [MemberData(nameof(CardNumbersOfOnePatron))]
    public async Task Rule_049_2_the_card_number_without_white_space_and_leading_zeros_finds_the_patron(string cardNumber)
    {
        var koha = new FakeHistoryGateway();
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, cardNumber, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal("123", koha.AskedCardNumber);
        Assert.Equal(51, koha.LastQuery!.PatronNumber);
    }

    [Fact]
    public async Task Rule_049_2_a_trailing_zero_is_part_of_the_card_number()
    {
        var koha = new FakeHistoryGateway();
        koha.Patrons.Add(new HistoryPerson(51, "120", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, "0120", 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal("120", koha.AskedCardNumber);
        Assert.Equal(51, koha.LastQuery!.PatronNumber);
    }

    [Fact]
    public async Task Rule_049_2_a_card_number_that_no_patron_has_is_patron_not_found_without_reading_the_log()
    {
        var koha = new FakeHistoryGateway();
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["returned"], "newestFirst", null, null, "0124", 1, 20));

        AssertError(result, HistoryErrorDefinitions.PatronNotFound);
        Assert.Equal(["patron by card number"], koha.Calls);
        Assert.Equal("124", koha.AskedCardNumber);
    }

    [Theory]
    [InlineData("0")]
    [InlineData(" 0000 ")]
    public async Task Rule_049_2_a_card_number_of_only_zeros_is_patron_not_found_without_calling_koha(string cardNumber)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, cardNumber, 1, 20));

        AssertError(result, HistoryErrorDefinitions.PatronNotFound);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12a")]
    [InlineData("12 3")]
    [InlineData("-123")]
    [InlineData("+123")]
    [InlineData("1.5")]
    [InlineData("\u0661\u0662\u0663")]
    public async Task Rule_049_1_a_card_number_that_is_empty_or_not_ascii_digits_is_refused_without_calling_koha(string cardNumber)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, cardNumber, 1, 20));

        AssertError(result, HistoryErrorDefinitions.InvalidCardNumber);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_049_3_the_patrons_number_reaches_koha_with_the_chosen_events_dates_and_order()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(2,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51)]),
        };
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(
            koha,
            new SearchHistoryRequest(["returned", "checkedOut"], "oldestFirst", "2026-12-01", "2026-12-13", "0123", 2, 1));

        Assert.Equal(2, result.Value!.Total);
        AssertQuery(
            koha,
            [HistoryEventFilter.CheckedOut, HistoryEventFilter.Returned],
            HistoryOrder.OldestFirst,
            At("2026-12-01T00:00:00+08:00"),
            At("2026-12-14T00:00:00+08:00"));
        Assert.Equal(51, koha.LastQuery!.PatronNumber);
        Assert.Equal((2, 1), (koha.LastPage!.Number, koha.LastPage.Size));
        Assert.Equal(["patron by card number", "log", "copies", "patrons"], koha.Calls);
    }

    [Fact]
    public async Task Rule_049_3_without_a_card_number_no_patron_is_looked_up_and_every_patrons_events_are_read()
    {
        var koha = WithOneReturn();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Null(koha.LastQuery!.PatronNumber);
        Assert.DoesNotContain("patron by card number", koha.Calls);
    }

    [Fact]
    public async Task A_card_number_of_21_characters_is_an_invalid_request_without_calling_koha()
    {
        var koha = new FakeHistoryGateway();
        koha.Patrons.Add(new HistoryPerson(51, new string('1', 20), "Mei Ling", "Tan"));
        var refusedKoha = new FakeHistoryGateway();

        var accepted = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, new string('1', 20), 1, 20));
        var refused = await ExecuteAsync(refusedKoha, new SearchHistoryRequest([], "newestFirst", null, null, new string('1', 21), 1, 20));

        Assert.True(accepted.IsSuccess);
        AssertError(refused, RequestErrorDefinitions.InvalidRequest);
        Assert.Empty(refusedKoha.Calls);
    }

    [Fact]
    public async Task When_koha_fails_to_find_the_patron_the_failure_reaches_the_caller_and_the_log_is_not_read()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var koha = new FakeHistoryGateway { PatronFailure = failure };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(
            () => ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, "123", 1, 20)));

        Assert.Same(failure, thrown);
        Assert.Equal(["patron by card number"], koha.Calls);
    }

    [Fact]
    public async Task A_patron_that_koha_no_longer_holds_is_null()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(1,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51)]),
        };

        var result = await ExecuteAsync(koha);

        Assert.Null(Assert.Single(result.Value!.Events).Patron);
    }

    [Fact]
    public async Task A_page_past_the_end_has_no_events_and_kohas_total_and_reads_nothing_else()
    {
        var koha = new FakeHistoryGateway { Log = new ListedPage<LoggedEvent>(12, []) };

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 5, 20));

        Assert.Equal((12, 0), (result.Value!.Total, result.Value.Events.Count));
        Assert.Equal(["log"], koha.Calls);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", "\t\n")]
    public async Task Rule_053_1_a_title_and_a_barcode_that_are_null_or_only_white_space_do_not_filter_and_no_copy_is_read(
        string? title,
        string? barcode)
    {
        var koha = WithOneReturn();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, title, barcode));

        Assert.True(result.IsSuccess);
        Assert.Null(koha.LastQuery!.CopyNumbers);
        Assert.Equal(["log", "copies", "titles", "patrons"], koha.Calls);
    }

    public static TheoryData<string?, string?, string[], string?> CopySearches => new()
    {
        { "harry", null, ["harry"], null },
        { " Harry  CHAMBER\tof\n", null, ["Harry", "CHAMBER", "of"], null },
        { "100%_\\", null, ["100%_\\"], null },
        { null, " ab-0012 ", [], "ab-0012" },
        { "  ", "AB-0012", [], "AB-0012" },
        { "harry chamber", "\tB7 ", ["harry", "chamber"], "B7" },
    };

    [Theory]
    [MemberData(nameof(CopySearches))]
    public async Task Rule_053_2_the_words_of_the_title_split_at_white_space_and_the_trimmed_barcode_find_the_copies(
        string? title,
        string? barcode,
        string[] words,
        string? expectedBarcode)
    {
        var koha = WithOneReturn();
        koha.FoundCopies.Add(7);

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, title, barcode));

        Assert.True(result.IsSuccess);
        var asked = koha.AskedCopies!.Value;
        Assert.Equal(words, asked.Words);
        Assert.Equal((expectedBarcode, 51), (asked.Barcode, asked.Limit));
    }

    [Fact]
    public async Task Rule_053_3_no_copy_that_matches_is_copy_not_found_and_the_log_is_not_read()
    {
        var koha = WithOneReturn();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["checkedOut"], "newestFirst", null, null, null, 1, 20, "harry", "B7"));

        AssertError(result, HistoryErrorDefinitions.CopyNotFound);
        Assert.Equal(["copies by title and barcode"], koha.Calls);
    }

    [Fact]
    public async Task Rule_053_4_more_than_50_copies_is_too_many_copies_and_the_log_is_not_read()
    {
        var koha = WithOneReturn();
        koha.FoundCopies.AddRange(Enumerable.Range(1, 60));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, "the", null));

        AssertError(result, HistoryErrorDefinitions.TooManyCopies);
        Assert.Equal(["copies by title and barcode"], koha.Calls);
        Assert.Equal(51, koha.AskedCopies!.Value.Limit);
    }

    [Fact]
    public async Task Rule_053_4_exactly_50_copies_are_read_from_the_log()
    {
        var koha = WithOneReturn();
        koha.FoundCopies.AddRange(Enumerable.Range(1, 50));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, "the", null));

        Assert.True(result.IsSuccess);
        Assert.Equal(Enumerable.Range(1, 50), koha.LastQuery!.CopyNumbers);
    }

    [Fact]
    public async Task Rule_053_5_the_matching_copies_reach_koha_with_the_events_dates_order_and_patron_after_the_patron_is_found()
    {
        var koha = WithOneReturn();
        koha.FoundCopies.AddRange([7, 9]);

        var result = await ExecuteAsync(
            koha,
            new SearchHistoryRequest(["checkedOut"], "oldestFirst", "2026-12-01", "2026-12-13", "0123", 2, 10, "harry chamber", null));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Total);
        AssertQuery(
            koha,
            [HistoryEventFilter.CheckedOut],
            HistoryOrder.OldestFirst,
            At("2026-12-01T00:00:00+08:00"),
            At("2026-12-14T00:00:00+08:00"));
        Assert.Equal(51, koha.LastQuery!.PatronNumber);
        Assert.Equal([7, 9], koha.LastQuery.CopyNumbers!);
        Assert.Equal((2, 10), (koha.LastPage!.Number, koha.LastPage.Size));
        Assert.Equal(["patron by card number", "copies by title and barcode", "log", "copies", "titles", "patrons"], koha.Calls);
    }

    [Fact]
    public async Task Part_053_3_a_card_number_that_no_patron_has_is_patron_not_found_before_the_copies_are_read()
    {
        var koha = WithOneReturn();
        koha.FoundCopies.Add(7);

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, "999", 1, 20, "harry", "B7"));

        AssertError(result, HistoryErrorDefinitions.PatronNotFound);
        Assert.Equal(["patron by card number"], koha.Calls);
    }

    [Fact]
    public async Task Part_053_3_a_title_of_101_characters_or_a_barcode_of_33_is_an_invalid_request_without_calling_koha()
    {
        var accepted = WithOneReturn();
        accepted.FoundCopies.Add(7);
        var longTitle = new FakeHistoryGateway();
        var longBarcode = new FakeHistoryGateway();

        var acceptedResult = await ExecuteAsync(
            accepted,
            new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, new string('a', 100), new string('b', 32)));
        var longTitleResult = await ExecuteAsync(
            longTitle,
            new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, new string('a', 101), null));
        var longBarcodeResult = await ExecuteAsync(
            longBarcode,
            new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, null, new string('b', 33)));

        Assert.True(acceptedResult.IsSuccess);
        AssertError(longTitleResult, RequestErrorDefinitions.InvalidRequest);
        AssertError(longBarcodeResult, RequestErrorDefinitions.InvalidRequest);
        Assert.Empty(longTitle.Calls);
        Assert.Empty(longBarcode.Calls);
    }

    [Fact]
    public async Task When_koha_fails_to_find_the_copies_the_failure_reaches_the_caller_and_the_log_is_not_read()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var koha = new FakeHistoryGateway { CopyFailure = failure };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(
            () => ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, null, "B7")));

        Assert.Same(failure, thrown);
        Assert.Equal(["copies by title and barcode"], koha.Calls);
    }

    private static FakeHistoryGateway WithOneReturn()
    {
        var koha = new FakeHistoryGateway
        {
            Log = new ListedPage<LoggedEvent>(1,
                [new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51)]),
        };
        koha.Copies.Add(new HistoryCopy(7, "B7", 42));
        koha.Titles.Add(new HistoryTitle(42, "The Little Prince"));
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));
        return koha;
    }

    private static void AssertQuery(
        FakeHistoryGateway koha,
        HistoryEventFilter[] events,
        HistoryOrder order,
        DateTimeOffset? since,
        DateTimeOffset? before)
    {
        var query = koha.LastQuery!;
        Assert.Equal(events, query.Events);
        Assert.Equal((order, since, before), (query.Order, query.Since, query.Before));
    }

    private static void AssertError(ApplicationResult<HistoryPageResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error!.Definition);
    }

    private static Task<ApplicationResult<HistoryPageResponse>> ExecuteAsync(FakeHistoryGateway koha, SearchHistoryRequest? request = null) =>
        new SearchHistoryUseCase(koha, new LibraryCalendar(TimeProvider.System, KualaLumpur))
            .ExecuteAsync(request ?? new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20), TestContext.Current.CancellationToken);
}
