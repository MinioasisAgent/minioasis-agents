using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

public sealed class ListMemberGroupsUseCaseTests
{
    [Fact]
    public async Task Behavior_14_lists_each_group_with_its_code_and_description()
    {
        var result = await ExecuteAsync(new FakeListMemberGroupsGateway(new GroupValue("FAMILY", "Family"), new GroupValue("SINGLE", "Single")));

        Assert.True(result.IsSuccess);
        Assert.Equal([new MemberGroupResponse("FAMILY", "Family"), new MemberGroupResponse("SINGLE", "Single")], result.Value);
    }

    [Fact]
    public async Task Behavior_19_answers_an_empty_list_when_koha_holds_none()
    {
        var result = await ExecuteAsync(new FakeListMemberGroupsGateway());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Behavior_20_orders_by_name_without_regard_to_case_then_by_code()
    {
        var result = await ExecuteAsync(new FakeListMemberGroupsGateway(
            new GroupValue("B", "adult"),
            new GroupValue("C", "Zebra"),
            new GroupValue("A", "Adult")));

        Assert.Equal(["A", "B", "C"], result.Value!.Select(group => group.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_20_gives_an_entry_without_a_description_its_code_as_its_name(string? description)
    {
        var result = await ExecuteAsync(new FakeListMemberGroupsGateway(
            new GroupValue("ZED", "Alpha"),
            new GroupValue("BETA", description)));

        Assert.Equal([new MemberGroupResponse("ZED", "Alpha"), new MemberGroupResponse("BETA", "BETA")], result.Value);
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
        var result = await ExecuteAsync(new FakeListMemberGroupsGateway(ListGatewayResult<GroupValue>.Failed(outcome)));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.list_groups", result.Error.Operation);
    }

    private static Task<ApplicationResult<IReadOnlyList<MemberGroupResponse>>> ExecuteAsync(FakeListMemberGroupsGateway gateway) =>
        new ListMemberGroupsUseCase(gateway).ExecuteAsync(TestContext.Current.CancellationToken);
}
