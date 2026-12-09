using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Members.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class LendBookUseCaseTests
{
    /// <summary>The moment of the loan on the test Koha in brief 007, part 3, rule 7: 2026-12-08 in UTC.</summary>
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T16:21:47Z", CultureInfo.InvariantCulture);

    private static readonly GetMemberResponse Member = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", MemberGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null);

    private static readonly LendBookGatewayResult Lent = LendBookGatewayResult.Lent(
        LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00"));

    [Fact]
    public async Task Lends_the_book_and_returns_the_loan_with_the_dates_of_kohas_time_zone()
    {
        var members = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member));
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(members, lend, new LendBookRequest("42", "  MO-0001\t"));

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new LoanResponse("232", "1232", "MO-0001", "The Little Prince", new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 23), Overdue: false),
            result.Value);
        Assert.Equal(42, members.LastMemberId!.Value);
        Assert.Equal(42, lend.LastMemberId!.Value);
        Assert.Equal("MO-0001", lend.LastBarcode!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_007_1_refuses_an_invalid_barcode_without_calling_koha(string barcode)
    {
        var members = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member));
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(members, lend, new LendBookRequest("42", barcode));

        Assert.Same(LoanErrorDefinitions.InvalidBarcode, result.Error!.Definition);
        Assert.Equal("loans.lend", result.Error.Operation);
        Assert.Equal((0, 0), (members.Calls, lend.Calls));
    }

    [Fact]
    public async Task Refuses_a_body_without_a_barcode_string_without_calling_koha()
    {
        var members = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member));
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(members, lend, new LendBookRequest("42", Barcode: null));

        Assert.Same(LoanErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Equal((0, 0), (members.Calls, lend.Calls));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("")]
    public async Task Refuses_an_invalid_member_id_before_the_body_without_calling_koha(string id)
    {
        var members = new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member));
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(members, lend, new LendBookRequest(id, Barcode: null));

        Assert.Same(MemberErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal((0, 0), (members.Calls, lend.Calls));
    }

    [Fact]
    public async Task Rule_007_2_stops_with_member_not_found_before_any_loan_request()
    {
        var members = new FakeGetMemberGateway(GetMemberGatewayResult.Failed(GetMemberOutcome.NotFound));
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(members, lend, new LendBookRequest("2147483647", "MO-0001"));

        Assert.Same(MemberErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
        Assert.Equal(0, lend.Calls);
    }

    [Theory]
    [InlineData(GetMemberOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetMemberOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetMemberOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_10_a_failed_read_of_the_member_lends_nothing(GetMemberOutcome outcome, string code)
    {
        var lend = new FakeLendBookGateway(Lent);

        var result = await ExecuteAsync(new FakeGetMemberGateway(GetMemberGatewayResult.Failed(outcome)), lend, new LendBookRequest("42", "MO-0001"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.lend", result.Error.Operation);
        Assert.Equal(0, lend.Calls);
    }

    [Fact]
    public async Task Reports_an_unknown_barcode_with_the_trimmed_barcode()
    {
        var result = await ExecuteAsync(
            new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member)),
            new FakeLendBookGateway(LendBookGatewayResult.Failed(LendBookOutcome.ItemNotFound)),
            new LendBookRequest("42", " MO-9999 "));

        Assert.Same(LoanErrorDefinitions.ItemNotFound, result.Error!.Definition);
        Assert.Equal("MO-9999", result.Error.Metadata["barcode"]);
    }

    [Theory]
    [InlineData(LendBookOutcome.AlreadyOnLoan, "loans.already_on_loan")]
    [InlineData(LendBookOutcome.MemberExpired, "loans.member_expired")]
    [InlineData(LendBookOutcome.MemberBlocked, "loans.member_blocked")]
    [InlineData(LendBookOutcome.MemberOwes, "loans.member_owes")]
    [InlineData(LendBookOutcome.TooMany, "loans.too_many")]
    [InlineData(LendBookOutcome.OnLoanToAnother, "loans.on_loan_to_another")]
    [InlineData(LendBookOutcome.Reserved, "loans.reserved")]
    [InlineData(LendBookOutcome.NotForLoan, "loans.not_for_loan")]
    [InlineData(LendBookOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(LendBookOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(LendBookOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_4_and_10_each_outcome_of_the_gateway_gives_its_error(LendBookOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member)),
            new FakeLendBookGateway(LendBookGatewayResult.Failed(outcome)),
            new LendBookRequest("42", "MO-0001"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.lend", result.Error.Operation);
        Assert.Empty(result.Error.Metadata);
    }

    [Fact]
    public async Task Rule_007_4_a_refusal_for_another_reason_names_kohas_codes_joined_by_a_comma()
    {
        var result = await ExecuteAsync(
            new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member)),
            new FakeLendBookGateway(LendBookGatewayResult.Refused(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED"])),
            new LendBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Equal("AGE_RESTRICTION, BIBLIO_ALREADY_ISSUED", result.Error.Metadata["reasons"]);
    }

    [Fact]
    public async Task Rule_007_6_a_refusal_without_reasons_leaves_the_reasons_to_the_message()
    {
        var result = await ExecuteAsync(
            new FakeGetMemberGateway(GetMemberGatewayResult.Found(Member)),
            new FakeLendBookGateway(LendBookGatewayResult.Refused([])),
            new LendBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Empty(result.Error.Metadata);
    }

    private static Task<ApplicationResult<LoanResponse>> ExecuteAsync(
        FakeGetMemberGateway members,
        FakeLendBookGateway lend,
        LendBookRequest request) =>
        new LendBookUseCase(members, lend, new FixedTimeProvider(Now)).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
