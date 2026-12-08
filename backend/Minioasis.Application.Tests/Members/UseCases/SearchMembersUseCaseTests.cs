using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

public sealed class SearchMembersUseCaseTests
{
    private static readonly PatronCategory[] Categories =
    [
        new("M3", "Member 3", 0m, IsStaff: false),
        new("NONAME", null, 0m, IsStaff: false),
        new("EMPTY", "", 0m, IsStaff: false),
        new("S1", "Staff", 0m, IsStaff: true),
        new("S2", "Librarian", 0m, IsStaff: true),
    ];

    private static FoundMember Member(string id, string categoryCode, bool expired = false) =>
        new(id, "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", categoryCode, "2027-12-04", expired);

    [Fact]
    public async Task Returns_the_total_and_each_member_with_its_member_type_name_in_the_order_of_the_gateway()
    {
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(
            120,
            [Member("7", "M3", expired: true), Member("3", "M3")]));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "  tan mei ");

        Assert.True(result.IsSuccess);
        Assert.Equal(120, result.Value.Total);
        Assert.Equal(
            [
                new MemberSummaryResponse("7", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Member 3", "2027-12-04", Expired: true),
                new MemberSummaryResponse("3", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "Member 3", "2027-12-04", Expired: false),
            ],
            result.Value.Members);
        Assert.Equal("tan mei", search.LastSearch!.Text);
    }

    [Fact]
    public async Task Rule_006_3_excludes_every_category_of_the_type_staff_and_rule_4_asks_for_at_most_50()
    {
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Total);
        Assert.Empty(result.Value.Members);
        Assert.Equal(["S1", "S2"], search.LastExcludedCategoryCodes!.Order(StringComparer.Ordinal));
        Assert.Equal(50, search.LastLimit);
    }

    [Theory]
    [InlineData("NONAME")]
    [InlineData("EMPTY")]
    [InlineData("GONE")]
    public async Task Rule_006_6_a_category_without_a_name_gives_its_code(string categoryCode)
    {
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(1, [Member("7", categoryCode)]));

        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(Categories), search, "tan");

        Assert.Equal(categoryCode, Assert.Single(result.Value!.Members).MemberTypeName);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Rule_006_1_refuses_an_invalid_text_without_calling_koha(string text)
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(categories, search, text);

        Assert.Same(MemberErrorDefinitions.InvalidSearch, result.Error!.Definition);
        Assert.Equal("members.search", result.Error.Operation);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Fact]
    public async Task Refuses_a_malformed_request_without_calling_koha()
    {
        var categories = new FakeListPatronCategoriesGateway(Categories);
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(0, []));

        var result = await new SearchMembersUseCase(categories, search)
            .ExecuteAsync(SearchMembersRequest.Malformed, TestContext.Current.CancellationToken);

        Assert.Same(MemberErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Equal(0, categories.Calls + search.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_006_7_a_failed_read_of_the_categories_gives_its_error_without_a_search(ListOutcome outcome, string code)
    {
        var search = new FakeSearchMembersGateway(SearchMembersGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(
            new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome)),
            search,
            "tan");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.search", result.Error.Operation);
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
            new FakeSearchMembersGateway(SearchMembersGatewayResult.Failed(outcome)),
            "tan");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.search", result.Error.Operation);
    }

    private static Task<ApplicationResult<MemberSearchResponse>> ExecuteAsync(
        FakeListPatronCategoriesGateway categories,
        FakeSearchMembersGateway search,
        string text) =>
        new SearchMembersUseCase(categories, search).ExecuteAsync(new SearchMembersRequest(text), TestContext.Current.CancellationToken);
}
