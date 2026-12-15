using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class SearchPatronsUseCaseTests
{
    private static readonly PatronCategory[] Categories =
    [
        new("M3", "Patron 3", 0m, IsStaff: false),
        new("NONAME", null, 0m, IsStaff: false),
        new("EMPTY", "", 0m, IsStaff: false),
        new("S1", "Staff", 0m, IsStaff: true),
        new("S2", "Librarian", 0m, IsStaff: true),
        new("D50", "Member", 0m, IsStaff: false, 12, Deposit: 50),
    ];

    private static FoundPatron Patron(string id, string categoryCode, bool expired = false, bool terminated = false, decimal balance = 0m) =>
        new(id, "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", categoryCode, PatronGender.Female, "2026-12-05", "2027-12-04", expired, "Pays in cash", terminated, balance);

    [Fact]
    public async Task Returns_the_total_and_each_patron_with_its_patron_type_name_in_the_order_of_the_gateway()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(
            120,
            [Patron("7", "M3", expired: true), Patron("3", "M3")]));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "  tan mei ");

        Assert.True(result.IsSuccess);
        Assert.Equal(120, result.Value.Total);
        Assert.Equal(
            [
                new PatronSummaryResponse("7", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Patron 3", PatronGender.Female, "2026-12-05", "2027-12-04", Expired: true, "Pays in cash", PatronState.Suspended),
                new PatronSummaryResponse("3", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Patron 3", PatronGender.Female, "2026-12-05", "2027-12-04", Expired: false, "Pays in cash"),
            ],
            result.Value.Patrons);
        Assert.Equal("tan mei", search.LastSearch!.Text);
    }

    [Theory]
    [InlineData(49.99, false, false, PatronState.Active)]
    [InlineData(50, false, false, PatronState.Suspended)]
    [InlineData(80, false, false, PatronState.Suspended)]
    [InlineData(0, false, true, PatronState.Terminated)]
    [InlineData(80, false, true, PatronState.Terminated)]
    [InlineData(80, true, true, PatronState.Terminated)]
    public async Task Rule_030_2_the_status_comes_from_the_termination_the_balance_and_the_deposit_of_the_type(
        decimal balance,
        bool expired,
        bool terminated,
        PatronState state)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(
            1,
            [Patron("7", "D50", expired, terminated, balance)]));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.Equal(state, Assert.Single(result.Value!.Patrons).State);
    }

    [Theory]
    [InlineData("tan")]
    [InlineData("")]
    public async Task Rule_016_4_asks_koha_to_exclude_every_category_of_the_type_staff(string text)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, text);

        Assert.True(result.IsSuccess);
        Assert.Equal(["S1", "S2"], search.LastExcludedCategoryCodes!.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \t　")]
    public async Task Rule_016_1_and_3_an_empty_text_matches_every_patron_newest_first(string text)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, text);

        Assert.True(result.IsSuccess);
        Assert.True(search.LastSearch!.MatchesEveryPatron);
        Assert.Equal(PatronOrder.NewestFirst, search.LastOrder);
    }

    [Fact]
    public async Task Rule_016_3_a_text_is_ordered_by_name()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.False(search.LastSearch!.MatchesEveryPatron);
        Assert.Equal(PatronOrder.ByName, search.LastOrder);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 20)]
    [InlineData(int.MaxValue, 100)]
    public async Task Rule_016_2_passes_a_valid_page_to_koha(int page, int pageSize)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan", page, pageSize);

        Assert.True(result.IsSuccess);
        Assert.Equal((page, pageSize), (search.LastPage!.Number, search.LastPage.Size));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task Rule_016_2_refuses_an_invalid_page_without_calling_koha(int page, int pageSize)
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(categories, search, "tan", page, pageSize);

        Assert.Same(PatronErrorDefinitions.InvalidPage, result.Error!.Definition);
        Assert.Equal("patrons.search", result.Error.Operation);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Fact]
    public async Task Rule_016_5_a_page_past_the_end_has_no_patrons_and_the_true_total()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(41, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "", 9, 20);

        Assert.Equal(41, result.Value!.Total);
        Assert.Empty(result.Value.Patrons);
    }

    [Theory]
    [InlineData("NONAME")]
    [InlineData("EMPTY")]
    [InlineData("GONE")]
    public async Task Rule_006_6_a_category_without_a_name_gives_its_code(string categoryCode)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", categoryCode)]));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.Equal(categoryCode, Assert.Single(result.Value!.Patrons).PatronTypeName);
    }

    [Fact]
    public async Task Rule_016_1_refuses_a_text_of_more_than_100_characters_without_calling_koha()
    {
        var text = new string('a', 101);
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(categories, search, text);

        Assert.Same(PatronErrorDefinitions.InvalidSearch, result.Error!.Definition);
        Assert.Equal("patrons.search", result.Error.Operation);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Fact]
    public async Task Refuses_a_malformed_request_without_calling_koha()
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await new SearchPatronsUseCase(categories, search, LateFinesReaders.Of())
            .ExecuteAsync(SearchPatronsRequest.Malformed, TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_006_7_a_failed_read_of_the_categories_gives_its_error_without_a_search(ListOutcome outcome, string code)
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(
            new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome)),
            search,
            "tan");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.search", result.Error.Operation);
        Assert.Equal(0, search.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_006_7_a_failed_search_gives_its_error(ListOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeListPatronCategoriesGateway(Categories),
            new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Failed(outcome)),
            "tan");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.search", result.Error.Operation);
    }

    [Fact]
    public async Task Rule_025_3_an_advanced_search_goes_to_koha_by_name_with_the_staff_categories_excluded()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", "M3")]));

        var result = await new SearchPatronsUseCase(new FakeListPatronCategoriesGateway(Categories), search, LateFinesReaders.Of()).ExecuteAsync(
            new SearchPatronsRequest(" ", 2, 10, new PatronAdvancedSearchRequest { AddressLine1 = "Ampang", DateEnrolledFrom = "2026-12-01" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal((1, "Patron 3"), (result.Value.Total, Assert.Single(result.Value.Patrons).PatronTypeName));
        Assert.Null(search.LastSearch);
        Assert.Equal(PatronTextField.AddressLine1, Assert.Single(search.LastAdvancedSearch!.Texts).Field);
        Assert.Equal(new DateOnly(2026, 12, 1), search.LastAdvancedSearch.DateEnrolled.From);
        Assert.Equal(PatronOrder.ByName, search.LastOrder);
        Assert.Equal(["S1", "S2"], search.LastExcludedCategoryCodes!.Order(StringComparer.Ordinal));
        Assert.Equal((2, 10), (search.LastPage!.Number, search.LastPage.Size));
    }

    [Fact]
    public async Task Rule_025_3_an_advanced_search_with_no_field_filled_lists_every_patron_newest_first()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await new SearchPatronsUseCase(new FakeListPatronCategoriesGateway(Categories), search, LateFinesReaders.Of()).ExecuteAsync(
            new SearchPatronsRequest("", 1, 20, new PatronAdvancedSearchRequest { FirstName = "  ", Gender = null }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(search.LastAdvancedSearch);
        Assert.True(search.LastSearch!.MatchesEveryPatron);
        Assert.Equal(PatronOrder.NewestFirst, search.LastOrder);
    }

    [Theory]
    [InlineData("A12")]
    [InlineData("000")]
    public async Task Rule_025_1_a_card_number_box_that_is_not_ascii_digits_gives_an_empty_page_without_calling_koha(string cardNumber)
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", "M3")]));

        var result = await new SearchPatronsUseCase(categories, search, LateFinesReaders.Of()).ExecuteAsync(
            new SearchPatronsRequest("", 1, 20, new PatronAdvancedSearchRequest { CardNumber = cardNumber, City = "Ipoh" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Total);
        Assert.Empty(result.Value.Patrons);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    public static TheoryData<string, string, PatronAdvancedSearchRequest, string> RefusedAdvancedSearches => new()
    {
        { "advanced with a text", "tan", new PatronAdvancedSearchRequest { LastName = "Tan" }, "patrons.invalid_request" },
        { "advanced, even empty, with a text", " tan ", new PatronAdvancedSearchRequest(), "patrons.invalid_request" },
        { "a gender outside the contract", "", new PatronAdvancedSearchRequest { Gender = "other" }, "patrons.invalid_request" },
        { "a date that is not YYYY-MM-DD", "", new PatronAdvancedSearchRequest { ExpiryDateTo = "2026-12-1" }, "patrons.invalid_request" },
        { "a text of 101 characters", "", new PatronAdvancedSearchRequest { Email = new string('a', 101) }, "patrons.invalid_search" },
        { "dates reversed", "", new PatronAdvancedSearchRequest { DateEnrolledFrom = "2026-12-02", DateEnrolledTo = "2026-12-01" }, "patrons.invalid_date_range" },
    };

    [Theory]
    [MemberData(nameof(RefusedAdvancedSearches))]
    public async Task Refuses_each_advanced_search_of_the_error_table_without_calling_koha(
        string name, string text, PatronAdvancedSearchRequest advanced, string code)
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await new SearchPatronsUseCase(categories, search, LateFinesReaders.Of()).ExecuteAsync(
            new SearchPatronsRequest(text, 1, 20, advanced),
            TestContext.Current.CancellationToken);

        Assert.True(code == result.Error?.Definition.Code, name);
        Assert.Equal("patrons.search", result.Error!.Operation);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_advanced_search_gives_its_error(ListOutcome outcome, string code)
    {
        var result = await new SearchPatronsUseCase(
                new FakeListPatronCategoriesGateway(Categories),
                new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Failed(outcome)),
                LateFinesReaders.Of())
            .ExecuteAsync(new SearchPatronsRequest("", 1, 20, new PatronAdvancedSearchRequest { City = "Ipoh" }), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
    }

    [Fact]
    public async Task Rule_036_2_the_list_suspends_a_patron_whose_balance_and_late_books_reach_the_deposit_from_one_read_of_late_loans()
    {
        // On 12 December at 0.50 a day: due 2 December is 5.00, due 3 December is 4.50.
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(6,
        [
            Patron("7", "D50", balance: 45m),
            Patron("8", "D50", balance: 45m),
            Patron("9", "M3"),
            Patron("3", "M3"),
            Patron("10", "D50", balance: 50m),
            Patron("11", "D50", expired: true),
        ]));
        var lateLoans = new FakeListLateLoansGateway
        {
            Answer = FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Read(
            [
                LateLoan(7, "2026-12-02"),
                LateLoan(8, "2026-12-03"),
                LateLoan(9, "2026-12-11"),
            ]),
        };
        var estimates = new FakeFineEstimateGateway();

        var result = await ExecuteAsync(search, LateFinesReaders.Of(lateLoans: lateLoans, estimates: estimates));

        Assert.Equal(
            [PatronState.Suspended, PatronState.Active, PatronState.Suspended, PatronState.Active, PatronState.Suspended, PatronState.Suspended],
            result.Value!.Patrons.Select(patron => patron.State));
        Assert.Equal(1, lateLoans.Calls);
        Assert.Equal([3, 7, 8, 9], lateLoans.LastPatronIds!.Select(id => id.Value).Order());
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.FromHours(8)), lateLoans.LastDueBefore);
        Assert.Equal(["D50", "M3"], estimates.RuleReads.Order(StringComparer.Ordinal));
        Assert.Equal(1, estimates.ClosedDayReads);
    }

    [Fact]
    public async Task Rule_036_2_reads_no_late_loans_when_nothing_on_the_page_needs_them()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(3,
        [
            Patron("10", "D50", balance: 50m),
            Patron("11", "D50", expired: true),
            Patron("12", "D50", terminated: true),
        ]));
        var lateLoans = new FakeListLateLoansGateway();

        var result = await ExecuteAsync(search, LateFinesReaders.Of(lateLoans: lateLoans));

        Assert.True(result.IsSuccess);
        Assert.Equal(0, lateLoans.Calls);
    }

    [Fact]
    public async Task Rule_036_1_reads_no_fine_rule_when_no_patron_on_the_page_has_a_late_loan()
    {
        var estimates = new FakeFineEstimateGateway();

        var result = await ExecuteAsync(
            new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", "D50", balance: 49.99m)])),
            LateFinesReaders.Of(estimates: estimates));

        Assert.Equal(PatronState.Active, Assert.Single(result.Value!.Patrons).State);
        Assert.Equal(0, estimates.Calls);
    }

    [Theory]
    [InlineData(FinesGatewayOutcome.Unavailable, "koha.unavailable")]
    [InlineData(FinesGatewayOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(FinesGatewayOutcome.InvalidResponse, "koha.invalid_response")]
    public async Task Step_036_6_a_failed_read_of_the_late_loans_fails_the_page(FinesGatewayOutcome outcome, string code)
    {
        var lateLoans = new FakeListLateLoansGateway { Answer = FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Failed(outcome) };

        var result = await ExecuteAsync(
            new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", "D50")])),
            LateFinesReaders.Of(lateLoans: lateLoans));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.search", result.Error.Operation);
    }

    [Fact]
    public async Task Step_036_6_a_failed_read_of_the_closed_days_fails_the_page_when_a_patron_has_a_late_loan()
    {
        var lateLoans = new FakeListLateLoansGateway
        {
            Answer = FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Read([LateLoan(7, "2026-12-02")]),
        };
        var estimates = new FakeFineEstimateGateway
        {
            ClosedDaysAnswer = FinesGatewayResult<IReadOnlySet<DateOnly>>.Failed(FinesGatewayOutcome.Unavailable),
        };

        var result = await ExecuteAsync(
            new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(1, [Patron("7", "D50")])),
            LateFinesReaders.Of(lateLoans: lateLoans, estimates: estimates));

        Assert.Equal("koha.unavailable", result.Error!.Definition.Code);
    }

    private static PatronLateLoan LateLoan(int patronId, string dueDate) =>
        new(
            PatronId.TryCreate(patronId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(patronId)),
            new LateLoan(DateTimeOffset.Parse($"{dueDate}T23:59:00+08:00", CultureInfo.InvariantCulture), Price: null));

    private static Task<ApplicationResult<PatronSearchResponse>> ExecuteAsync(FakeSearchPatronsGateway search, LateFinesSoFarReader lateFines) =>
        new SearchPatronsUseCase(new FakeListPatronCategoriesGateway(Categories), search, lateFines).ExecuteAsync(
            new SearchPatronsRequest("tan", 1, 20),
            TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<PatronSearchResponse>> ExecuteAsync(
        FakeListPatronCategoriesGateway categories,
        FakeSearchPatronsGateway search,
        string text,
        int page = 1,
        int pageSize = 20) =>
        new SearchPatronsUseCase(categories, search, LateFinesReaders.Of()).ExecuteAsync(
            new SearchPatronsRequest(text, page, pageSize),
            TestContext.Current.CancellationToken);
}
