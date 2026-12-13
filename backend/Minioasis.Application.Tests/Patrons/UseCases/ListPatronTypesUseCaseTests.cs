using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class ListPatronTypesUseCaseTests
{
    [Fact]
    public async Task Behavior_13_lists_each_category_that_is_not_of_the_type_staff_with_its_code_name_and_fee()
    {
        var gateway = new FakeListPatronCategoriesGateway(
            new PatronCategory("M3", "3-book patron", 0m, IsStaff: false),
            new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
            new PatronCategory("M5", "5-book patron", 30.5m, IsStaff: false));

        var result = await ExecuteAsync(gateway);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [new PatronTypeResponse("M3", "3-book patron", 0m, null, null, null, null, null, null, null, null, null), new PatronTypeResponse("M5", "5-book patron", 30.5m, null, null, null, null, null, null, null, null, null)],
            result.Value);
    }

    [Fact]
    public async Task Behavior_19_answers_an_empty_list_when_koha_holds_none()
    {
        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Behavior_19_answers_an_empty_list_when_koha_holds_only_staff_categories()
    {
        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(new PatronCategory("S", "Staff", 0m, IsStaff: true)));

        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task Behavior_20_orders_by_name_without_regard_to_case_then_by_code()
    {
        var gateway = new FakeListPatronCategoriesGateway(
            new PatronCategory("B", "adult", 0m, IsStaff: false),
            new PatronCategory("C", "Zebra", 0m, IsStaff: false),
            new PatronCategory("A", "Adult", 0m, IsStaff: false));

        var result = await ExecuteAsync(gateway);

        Assert.Equal(["A", "B", "C"], result.Value!.Select(type => type.Id));
    }

    [Fact]
    public async Task Behavior_20_orders_names_by_ordinal_comparison_and_equal_names_by_ordinal_code()
    {
        var gateway = new FakeListPatronCategoriesGateway(
            new PatronCategory("b", "Same", 0m, IsStaff: false),
            new PatronCategory("_", "x", 0m, IsStaff: false),
            new PatronCategory("B", "same", 0m, IsStaff: false),
            new PatronCategory("a", "Å", 0m, IsStaff: false));

        var result = await ExecuteAsync(gateway);

        // Ordinal without case: "SAME" < "X" < "Å"; equal names by ordinal code: "B" < "b".
        Assert.Equal(["B", "b", "_", "a"], result.Value!.Select(type => type.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_20_gives_an_entry_without_a_name_its_code_as_its_name_and_orders_by_it(string? name)
    {
        var gateway = new FakeListPatronCategoriesGateway(
            new PatronCategory("ZED", "Alpha", 0m, IsStaff: false),
            new PatronCategory("BETA", name, 0m, IsStaff: false));

        var result = await ExecuteAsync(gateway);

        Assert.Equal([new PatronTypeResponse("ZED", "Alpha", 0m, null, null, null, null, null, null, null, null, null), new PatronTypeResponse("BETA", "BETA", 0m, null, null, null, null, null, null, null, null, null)], result.Value);
    }

    [Theory]
    [InlineData(1, "2027-01-10")]
    [InlineData(12, "2027-12-11")]
    [InlineData(null, null)]
    [InlineData(2, null)]
    [InlineData(24, null)]
    public async Task Rule_028_5_gives_each_type_the_expiration_date_of_a_patron_added_today_or_null(int? months, string? end)
    {
        var gateway = new FakeListPatronCategoriesGateway(new PatronCategory("M", "Patron", 0m, IsStaff: false, MembershipMonths: months));

        var result = await ExecuteAsync(gateway);

        var type = Assert.Single(result.Value!);
        Assert.Equal(months, type.MembershipMonths);
        Assert.Equal(end is null ? null : DateOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture), type.NewMembershipEnd);
    }

    public static TheoryData<ListOutcome, string> Failures => new()
    {
        { ListOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { ListOutcome.InvalidResponse, "koha.invalid_response" },
        { ListOutcome.Unavailable, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Behavior_15_each_failure_of_the_gateway_gives_its_error(ListOutcome outcome, string code)
    {
        var result = await ExecuteAsync(new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome)));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.list_types", result.Error.Operation);
    }

    [Fact]
    public async Task Behavior_004_01_gives_each_patron_type_its_membership_length_and_the_limits_of_its_own_rules()
    {
        var koha = new FakePatronTypeKoha(
            new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
            new PatronCategory("FREE", "Free patron", 0m, IsStaff: false),
            new PatronCategory("STAFF", "Staff", 0m, IsStaff: true, MembershipMonths: 99))
        {
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(
            [
                new PatronTypeRuleEntry("STAFF", new StoredPatronTypeLimits(50, 30, 9, 30, 0m, 9, 9)),
                new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3)),
                new PatronTypeRuleEntry("gold", new StoredPatronTypeLimits(9, 9, 9, 9, 9m, 9, 9)),
            ]),
        };

        var result = await new ListPatronTypesUseCase(koha, koha, LibraryCalendars.On()).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [
                new PatronTypeResponse("FREE", "Free patron", 0m, null, null, null, null, null, null, null, null, null),
                new PatronTypeResponse("GOLD", "Gold", 30m, 12, 3, 21, 2, 14, 0.5m, 5, 3, new DateOnly(2027, 12, 11)),
            ],
            result.Value);
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_01_keeps_a_null_limit_of_the_rules_as_null()
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", "Gold", 0m, IsStaff: false))
        {
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(
                [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, null, 2, null, null, null, 4))]),
        };

        var result = await new ListPatronTypesUseCase(koha, koha, LibraryCalendars.On()).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal([new PatronTypeResponse("GOLD", "Gold", 0m, null, 3, null, 2, null, null, null, 4, null)], result.Value);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Behavior_004_03_each_failure_of_the_rules_gives_its_error_and_no_list(ListOutcome outcome, string code)
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", "Gold", 0m, IsStaff: false))
        {
            Rules = ListGatewayResult<PatronTypeRuleEntry>.Failed(outcome),
        };

        var result = await new ListPatronTypesUseCase(koha, koha, LibraryCalendars.On()).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.list_types", result.Error.Operation);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Behavior_004_03_a_failure_of_the_categories_gives_its_error_and_the_rules_are_not_read(
        ListOutcome outcome,
        string code)
    {
        var koha = new FakePatronTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await new ListPatronTypesUseCase(koha, koha, LibraryCalendars.On()).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(["categories"], koha.Calls);
    }

    private static Task<Minioasis.Application.Shared.Results.ApplicationResult<IReadOnlyList<PatronTypeResponse>>> ExecuteAsync(
        FakeListPatronCategoriesGateway gateway) =>
        new ListPatronTypesUseCase(gateway, new FakePatronTypeKoha(), LibraryCalendars.On()).ExecuteAsync(TestContext.Current.CancellationToken);
}
