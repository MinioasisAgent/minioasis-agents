using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

public sealed class GetMemberUseCaseTests
{
    private static readonly GetMemberResponse Record = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", MemberGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null);

    [Fact]
    public async Task Behavior_21_returns_the_record_that_the_gateway_found()
    {
        var gateway = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Record));

        var result = await new GetMemberUseCase(gateway).ExecuteAsync(new GetMemberRequest("42"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Same(Record, result.Value);
        Assert.Equal(42, gateway.LastMemberId!.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_24_refuses_an_invalid_id_without_calling_koha(string? id)
    {
        var gateway = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Record));

        var result = await new GetMemberUseCase(gateway).ExecuteAsync(new GetMemberRequest(id), TestContext.Current.CancellationToken);

        Assert.Same(MemberErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal("members.get", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Behavior_23_reports_a_member_that_koha_does_not_have_as_not_found_with_its_number()
    {
        var gateway = new FakeGetMemberGateway(GetMemberGatewayResult.Failed(GetMemberOutcome.NotFound));

        var result = await new GetMemberUseCase(gateway).ExecuteAsync(new GetMemberRequest("2147483647"), TestContext.Current.CancellationToken);

        Assert.Same(MemberErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(GetMemberOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetMemberOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetMemberOutcome.Unavailable, "koha.unavailable")]
    public async Task Behavior_24_each_failure_of_the_gateway_gives_its_error(GetMemberOutcome outcome, string code)
    {
        var gateway = new FakeGetMemberGateway(GetMemberGatewayResult.Failed(outcome));

        var result = await new GetMemberUseCase(gateway).ExecuteAsync(new GetMemberRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.get", result.Error.Operation);
    }
}
