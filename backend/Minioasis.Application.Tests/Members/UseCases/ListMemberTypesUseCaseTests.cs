using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

public sealed class ListMemberTypesUseCaseTests
{
    [Fact]
    public async Task Behavior_13_lists_each_category_that_is_not_of_the_type_staff_with_its_code_name_and_fee()
    {
        var gateway = new FakeListPatronCategoriesGateway(
            new PatronCategory("M3", "3-book member", 0m, IsStaff: false),
            new PatronCategory("STAFF", "Staff", 0m, IsStaff: true),
            new PatronCategory("M5", "5-book member", 30.5m, IsStaff: false));

        var result = await ExecuteAsync(gateway);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [new MemberTypeResponse("M3", "3-book member", 0m, null, null, null, null, null, null), new MemberTypeResponse("M5", "5-book member", 30.5m, null, null, null, null, null, null)],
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

        Assert.Equal([new MemberTypeResponse("ZED", "Alpha", 0m, null, null, null, null, null, null), new MemberTypeResponse("BETA", "BETA", 0m, null, null, null, null, null, null)], result.Value);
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
        Assert.Equal("members.list_types", result.Error.Operation);
    }

    [Fact]
    public async Task Behavior_004_01_gives_each_member_type_its_membership_length_and_the_limits_of_its_own_rules()
    {
        var koha = new FakeMemberTypeKoha(
            new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
            new PatronCategory("FREE", "Free member", 0m, IsStaff: false),
            new PatronCategory("STAFF", "Staff", 0m, IsStaff: true, MembershipMonths: 99))
        {
            Rules = ListGatewayResult<MemberTypeRuleEntry>.Listed(
            [
                new MemberTypeRuleEntry("STAFF", new StoredMemberTypeLimits(50, 30, 9, 30, 0m)),
                new MemberTypeRuleEntry("GOLD", new StoredMemberTypeLimits(3, 21, 2, 14, 0.5m)),
                new MemberTypeRuleEntry("gold", new StoredMemberTypeLimits(9, 9, 9, 9, 9m)),
            ]),
        };

        var result = await new ListMemberTypesUseCase(koha, koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [
                new MemberTypeResponse("FREE", "Free member", 0m, null, null, null, null, null, null),
                new MemberTypeResponse("GOLD", "Gold", 30m, 12, 3, 21, 2, 14, 0.5m),
            ],
            result.Value);
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_01_keeps_a_null_limit_of_the_rules_as_null()
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("GOLD", "Gold", 0m, IsStaff: false))
        {
            Rules = ListGatewayResult<MemberTypeRuleEntry>.Listed(
                [new MemberTypeRuleEntry("GOLD", new StoredMemberTypeLimits(3, null, 2, null, null))]),
        };

        var result = await new ListMemberTypesUseCase(koha, koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal([new MemberTypeResponse("GOLD", "Gold", 0m, null, 3, null, 2, null, null)], result.Value);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Behavior_004_03_each_failure_of_the_rules_gives_its_error_and_no_list(ListOutcome outcome, string code)
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("GOLD", "Gold", 0m, IsStaff: false))
        {
            Rules = ListGatewayResult<MemberTypeRuleEntry>.Failed(outcome),
        };

        var result = await new ListMemberTypesUseCase(koha, koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.list_types", result.Error.Operation);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Behavior_004_03_a_failure_of_the_categories_gives_its_error_and_the_rules_are_not_read(
        ListOutcome outcome,
        string code)
    {
        var koha = new FakeMemberTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await new ListMemberTypesUseCase(koha, koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(["categories"], koha.Calls);
    }

    private static Task<Minioasis.Application.Shared.Results.ApplicationResult<IReadOnlyList<MemberTypeResponse>>> ExecuteAsync(
        FakeListPatronCategoriesGateway gateway) =>
        new ListMemberTypesUseCase(gateway, new FakeMemberTypeKoha()).ExecuteAsync(TestContext.Current.CancellationToken);
}
