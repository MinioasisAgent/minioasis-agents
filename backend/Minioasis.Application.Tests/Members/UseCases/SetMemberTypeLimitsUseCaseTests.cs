using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

/// <summary>
/// The change of the limits of a member type (brief 004, part 3; behaviors 12 to 15 at the use case).
/// </summary>
public sealed class SetMemberTypeLimitsUseCaseTests
{
    [Fact]
    public async Task Behavior_004_12_sets_the_five_limits_of_an_existing_member_type()
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, Request("GOLD", "4", "7", "1", "5", "1.25"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new SetMemberTypeLimitsResponse("GOLD"), result.Value);
        Assert.Equal(["categories", "set GOLD"], koha.Calls);
        Assert.Equal(
            (4, 7, 1, 5, 1.25m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
    }

    public static TheoryData<int, string> FieldErrors => new()
    {
        { 0, "member_types.invalid_book_limit" },
        { 1, "member_types.invalid_loan_days" },
        { 2, "member_types.invalid_renewals" },
        { 3, "member_types.invalid_renewal_days" },
        { 4, "member_types.invalid_fine_per_day" },
    };

    [Theory]
    [MemberData(nameof(FieldErrors))]
    public async Task Behavior_004_13_answers_an_invalid_limit_with_its_code_and_does_not_call_koha(int index, string code)
    {
        var koha = Koha();
        string?[] values = ["3", "21", "2", "14", "0.5"];
        values[index] = null;

        var result = await ExecuteAsync(koha, Request("GOLD", values[0], values[1], values[2], values[3], values[4]));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.set_limits", result.Error.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_13_names_the_earlier_limit_when_two_are_not_valid()
    {
        var result = await ExecuteAsync(Koha(), Request("GOLD", "0", "0", "2", "14", "0.5"));

        Assert.Equal("member_types.invalid_book_limit", result.Error!.Definition.Code);
    }

    [Fact]
    public async Task Behavior_004_13_answers_a_malformed_body_with_invalid_request_and_does_not_call_koha()
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, SetMemberTypeLimitsRequest.Malformed("GOLD"));

        Assert.Equal("member_types.invalid_request", result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("STAFF")]
    [InlineData("gold")]
    [InlineData("Gold")]
    [InlineData("GOLD ")]
    [InlineData("")]
    public async Task Behavior_004_14_answers_404_for_an_id_that_no_member_type_has_and_does_not_send_the_rules(string id)
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, Request(id, "3", "21", "2", "14", "0.5"));

        Assert.Equal("member_types.not_found", result.Error!.Definition.Code);
        Assert.Equal("member_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<ListOutcome, string> ReadFailures => new()
    {
        { ListOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { ListOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { ListOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public async Task Behavior_004_15_a_failure_of_the_read_gives_its_error_and_the_rules_are_not_sent(ListOutcome outcome, string code)
    {
        var koha = new FakeMemberTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<MemberTypeWriteOutcome, string> WriteFailures => new()
    {
        { MemberTypeWriteOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { MemberTypeWriteOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { MemberTypeWriteOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(WriteFailures))]
    public async Task Behavior_004_15_a_failure_of_the_rules_gives_its_error(MemberTypeWriteOutcome outcome, string code)
    {
        var koha = Koha();
        koha.Set = outcome;

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories", "set GOLD"], koha.Calls);
    }

    private static FakeMemberTypeKoha Koha() => new(
        new PatronCategory("GOLD", "Gold", 30m, IsStaff: false),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true));

    private static Task<ApplicationResult<SetMemberTypeLimitsResponse>> ExecuteAsync(
        FakeMemberTypeKoha koha,
        SetMemberTypeLimitsRequest request) =>
        new SetMemberTypeLimitsUseCase(koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static SetMemberTypeLimitsRequest Request(
        string id,
        string? bookLimit,
        string? loanDays,
        string? renewals,
        string? renewalDays,
        string? finePerDay) =>
        new(id, bookLimit, loanDays, renewals, renewalDays, finePerDay);
}
