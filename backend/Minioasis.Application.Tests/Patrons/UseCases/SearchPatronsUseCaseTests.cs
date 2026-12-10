using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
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
    ];

    private static FoundPatron Patron(string id, string categoryCode, bool expired = false) =>
        new(id, "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", categoryCode, "2027-12-04", expired);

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
                new PatronSummaryResponse("7", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Patron 3", "2027-12-04", Expired: true),
                new PatronSummaryResponse("3", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Patron 3", "2027-12-04", Expired: false),
            ],
            result.Value.Patrons);
        Assert.Equal("tan mei", search.LastSearch!.Text);
    }

    [Fact]
    public async Task Rule_006_3_excludes_every_category_of_the_type_staff_and_rule_4_asks_for_at_most_50()
    {
        var search = new FakeSearchPatronsGateway(SearchPatronsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Total);
        Assert.Empty(result.Value.Patrons);
        Assert.Equal(["S1", "S2"], search.LastExcludedCategoryCodes!.Order(StringComparer.Ordinal));
        Assert.Equal(50, search.LastLimit);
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

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Rule_006_1_refuses_an_invalid_text_without_calling_koha(string text)
    {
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

        var result = await new SearchPatronsUseCase(categories, search)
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

    private static Task<ApplicationResult<PatronSearchResponse>> ExecuteAsync(
        FakeListPatronCategoriesGateway categories,
        FakeSearchPatronsGateway search,
        string text) =>
        new SearchPatronsUseCase(categories, search).ExecuteAsync(new SearchPatronsRequest(text), TestContext.Current.CancellationToken);
}
