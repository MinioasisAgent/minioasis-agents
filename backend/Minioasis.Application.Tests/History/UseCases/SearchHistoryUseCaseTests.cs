using Minioasis.Application.History.Errors;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.History.Results;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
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
            Log = HistoryLogGatewayResult.Listed(57,
            [
                new LoggedEvent(At("2026-12-13T15:02:11+08:00"), HistoryEventKind.Returned, CopyNumber: 7, PatronNumber: 51),
                new LoggedEvent(At("2026-12-13T14:40:00+08:00"), HistoryEventKind.TitleRemoved, RemovedTitle: "Old Atlas"),
            ]),
        };
        koha.Copies.Add(new HistoryCopy(7, "B000123", 42));
        koha.Titles.Add(new HistoryTitle(42, "The Little Prince"));
        koha.Patrons.Add(new HistoryPerson(51, "123", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, 3, 25));

        Assert.True(result.IsSuccess);
        AssertQuery(koha, [], HistoryOrder.NewestFirst, null, null);
        Assert.Equal((3, 25), (koha.LastPage!.Number, koha.LastPage.Size));
        Assert.Equal(57, result.Value.Total);
        Assert.Equal(
            [
                new HistoryEventResponse(At("2026-12-13T15:02:11+08:00"), HistoryEventKind.Returned, "42", "The Little Prince", "B000123", new HistoryPatronResponse("51", "123", "Tan, Mei Ling")),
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
        { "copyRemoved", HistoryEventFilter.CopyRemoved },
        { "titleRemoved", HistoryEventFilter.TitleRemoved },
    };

    [Theory]
    [MemberData(nameof(Events))]
    public async Task Step_034_4_each_event_of_the_filter_reaches_koha(string chosen, HistoryEventFilter expected)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([chosen], "newestFirst", null, null, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal([expected], koha.LastQuery!.Events);
    }

    /// <summary>The eight values of <c>events</c> in the contract.</summary>
    private static readonly string[] AllEvents =
        ["checkedOut", "returned", "renewed", "titleAdded", "copyAdded", "lostOrFound", "copyRemoved", "titleRemoved"];

    [Fact]
    public async Task Part_035_3_several_events_reach_koha_together_and_all_eight_are_accepted()
    {
        var two = new FakeHistoryGateway();
        var eight = new FakeHistoryGateway();

        var twoResult = await ExecuteAsync(two, new SearchHistoryRequest(["returned", "checkedOut"], "newestFirst", null, null, 1, 20));
        var eightResult = await ExecuteAsync(eight, new SearchHistoryRequest(AllEvents, "newestFirst", null, null, 1, 20));

        Assert.True(twoResult.IsSuccess);
        Assert.Equal([HistoryEventFilter.CheckedOut, HistoryEventFilter.Returned], two.LastQuery!.Events);
        Assert.True(eightResult.IsSuccess);
        Assert.Equal(Enum.GetValues<HistoryEventFilter>(), eight.LastQuery!.Events);
    }

    [Fact]
    public async Task Rule_035_1_a_repeated_event_counts_once_and_the_answer_is_the_same_as_with_it_once()
    {
        var once = WithOneReturn();
        var repeated = WithOneReturn();

        var onceResult = await ExecuteAsync(once, new SearchHistoryRequest(["returned", "renewed"], "newestFirst", null, null, 1, 20));
        var repeatedResult = await ExecuteAsync(
            repeated,
            new SearchHistoryRequest(["returned", "renewed", "returned", "renewed", "returned"], "newestFirst", null, null, 1, 20));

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

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["returned"], chosen, "2026-12-01", "2026-12-13", 2, 20));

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
            Log = HistoryLogGatewayResult.Listed(31,
            [
                new LoggedEvent(At("2026-12-13T14:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7),
                new LoggedEvent(At("2026-12-13T15:00:00+08:00"), HistoryEventKind.Returned, CopyNumber: 7),
            ]),
        };

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "oldestFirst", null, null, 1, 20));

        Assert.Equal(31, result.Value!.Total);
        Assert.Equal([HistoryEventKind.CheckedOut, HistoryEventKind.Returned], result.Value.Events.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task Rule_034_2_each_date_is_a_whole_day_in_the_library_time_zone()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "2026-12-01", "2026-12-13", 1, 20));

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

        var result = await ExecuteAsync(koha, new SearchHistoryRequest(["returned"], "newestFirst", from, to, 1, 20));

        Assert.True(result.IsSuccess);
        Assert.Equal(from is null ? null : new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery!.Since);
        Assert.Equal(to is null ? null : new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8)), koha.LastQuery.Before);
    }

    [Fact]
    public async Task Rule_034_2_the_first_and_the_last_day_that_a_date_can_name_set_no_bound()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "0001-01-01", "9999-12-31", 1, 20));

        Assert.True(result.IsSuccess);
        AssertQuery(koha, [], HistoryOrder.NewestFirst, null, null);
    }

    [Fact]
    public async Task Rule_034_2_a_from_date_after_the_to_date_is_refused_without_calling_koha()
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", "2026-12-14", "2026-12-13", 1, 20));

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

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, page, pageSize));

        AssertError(result, HistoryErrorDefinitions.InvalidPage);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    public async Task Rule_034_1_the_page_sizes_at_the_limits_are_accepted(int page, int pageSize)
    {
        var result = await ExecuteAsync(new FakeHistoryGateway(), new SearchHistoryRequest([], "newestFirst", null, null, page, pageSize));

        Assert.True(result.IsSuccess);
    }

    public static TheoryData<string, SearchHistoryRequest> InvalidRequests => new()
    {
        { "malformed body", SearchHistoryRequest.Malformed },
        { "unknown event", new SearchHistoryRequest(["markedLost"], "newestFirst", null, null, 1, 20) },
        { "event in another case", new SearchHistoryRequest(["CheckedOut"], "newestFirst", null, null, 1, 20) },
        { "empty event", new SearchHistoryRequest([string.Empty], "newestFirst", null, null, 1, 20) },
        { "unknown event after a known one", new SearchHistoryRequest(["returned", "renewal"], "newestFirst", null, null, 1, 20) },
        { "nine events", new SearchHistoryRequest([.. AllEvents, "returned"], "newestFirst", null, null, 1, 20) },
        { "nine times the same event", new SearchHistoryRequest([.. Enumerable.Repeat("returned", 9)], "newestFirst", null, null, 1, 20) },
        { "unknown order", new SearchHistoryRequest([], "newest", null, null, 1, 20) },
        { "order in another case", new SearchHistoryRequest([], "OldestFirst", null, null, 1, 20) },
        { "empty order", new SearchHistoryRequest([], string.Empty, null, null, 1, 20) },
        { "from not a date", new SearchHistoryRequest([], "newestFirst", "13/12/2026", null, 1, 20) },
        { "to with a time", new SearchHistoryRequest([], "newestFirst", null, "2026-12-13T00:00:00", 1, 20) },
        { "impossible date", new SearchHistoryRequest([], "newestFirst", "2026-02-30", null, 1, 20) },
        { "malformed date and invalid page", new SearchHistoryRequest([], "newestFirst", "x", null, 0, 0) },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task An_invalid_request_is_refused_without_calling_koha(string name, SearchHistoryRequest request)
    {
        var koha = new FakeHistoryGateway();

        var result = await ExecuteAsync(koha, request);

        Assert.True(result.Error?.Definition == HistoryErrorDefinitions.InvalidRequest, name);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_034_4_a_removed_copy_has_the_barcode_of_its_removal_and_the_title_that_koha_still_holds()
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(2,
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
            Log = HistoryLogGatewayResult.Listed(1,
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
            Log = HistoryLogGatewayResult.Listed(6,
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
            Log = HistoryLogGatewayResult.Listed(3,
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
    [InlineData("Mei Ling", "Tan", "Tan, Mei Ling")]
    [InlineData(null, "Tan", "Tan")]
    [InlineData("Mei Ling", null, "Mei Ling")]
    [InlineData("  ", "Tan", "Tan")]
    [InlineData(null, null, null)]
    public async Task Step_034_2_the_patron_is_named_last_name_comma_first_name_or_the_part_that_koha_holds(
        string? firstName,
        string? lastName,
        string? expected)
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51)]),
        };
        koha.Patrons.Add(new HistoryPerson(51, null, firstName, lastName));

        var result = await ExecuteAsync(koha);

        Assert.Equal(new HistoryPatronResponse("51", null, expected), Assert.Single(result.Value!.Events).Patron);
    }

    [Fact]
    public async Task A_patron_that_koha_no_longer_holds_is_null()
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51)]),
        };

        var result = await ExecuteAsync(koha);

        Assert.Null(Assert.Single(result.Value!.Events).Patron);
    }

    [Fact]
    public async Task A_page_past_the_end_has_no_events_and_kohas_total_and_reads_nothing_else()
    {
        var koha = new FakeHistoryGateway { Log = HistoryLogGatewayResult.Listed(12, []) };

        var result = await ExecuteAsync(koha, new SearchHistoryRequest([], "newestFirst", null, null, 5, 20));

        Assert.Equal((12, 0), (result.Value!.Total, result.Value.Events.Count));
        Assert.Equal(["log"], koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Each_failure_to_read_the_log_is_the_error_of_brief_001(ListOutcome outcome, string code)
    {
        var koha = new FakeHistoryGateway { Log = HistoryLogGatewayResult.Failed(outcome) };

        var result = await ExecuteAsync(koha);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("history.search", result.Error.Operation);
    }

    [Theory]
    [InlineData("copies", ListOutcome.Unavailable, "koha.unavailable")]
    [InlineData("titles", ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData("patrons", ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    public async Task A_failed_read_of_the_records_returns_nothing_in_part(string read, ListOutcome outcome, string code)
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1,
                [new LoggedEvent(At("2026-12-13T16:00:00+08:00"), HistoryEventKind.CheckedOut, CopyNumber: 7, PatronNumber: 51)]),
            FailingRead = read,
            Failure = outcome,
        };
        koha.Copies.Add(new HistoryCopy(7, "B7", 42));

        var result = await ExecuteAsync(koha);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("history.search", result.Error.Operation);
    }

    private static FakeHistoryGateway WithOneReturn()
    {
        var koha = new FakeHistoryGateway
        {
            Log = HistoryLogGatewayResult.Listed(1,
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
        Assert.Equal("history.search", result.Error.Operation);
    }

    private static Task<ApplicationResult<HistoryPageResponse>> ExecuteAsync(FakeHistoryGateway koha, SearchHistoryRequest? request = null) =>
        new SearchHistoryUseCase(koha, new LibraryCalendar(TimeProvider.System, KualaLumpur))
            .ExecuteAsync(request ?? new SearchHistoryRequest([], "newestFirst", null, null, 1, 20), TestContext.Current.CancellationToken);
}
