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
/// The add of a member type (brief 004, part 3; behaviors 4 to 10 at the use case).
/// </summary>
public sealed class AddMemberTypeUseCaseTests
{
    [Fact]
    public async Task Behavior_004_04_creates_the_category_then_sets_its_rules_and_answers_with_the_values_of_the_request()
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("SPIKE", "Spike", 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: "  3-book member  ", enrolmentFee: "10.50"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new MemberTypeResponse("3BOOKMEMBE", "3-book member", 10.5m, 12, 3, 21, 2, 14, 0.5m), result.Value);
        Assert.Equal(["categories", "create 3BOOKMEMBE", "set 3BOOKMEMBE"], koha.Calls);
        Assert.Equal("3-book member", koha.CreatedType!.Name);
        Assert.Equal(10.5m, koha.CreatedType.EnrolmentFee);
        Assert.Equal(12, koha.CreatedType.MembershipMonths);
        Assert.Same(koha.CreatedType.Limits, koha.SetLimits);
    }

    public static TheoryData<MemberTypeField, string> FieldErrors => new()
    {
        { MemberTypeField.Name, "member_types.invalid_name" },
        { MemberTypeField.BookLimit, "member_types.invalid_book_limit" },
        { MemberTypeField.EnrolmentFee, "member_types.invalid_enrolment_fee" },
        { MemberTypeField.MembershipMonths, "member_types.invalid_membership_months" },
        { MemberTypeField.LoanDays, "member_types.invalid_loan_days" },
        { MemberTypeField.Renewals, "member_types.invalid_renewals" },
        { MemberTypeField.RenewalDays, "member_types.invalid_renewal_days" },
        { MemberTypeField.FinePerDay, "member_types.invalid_fine_per_day" },
    };

    [Theory]
    [MemberData(nameof(FieldErrors))]
    public async Task Behavior_004_05_answers_an_invalid_field_with_its_code_and_does_not_call_koha(
        MemberTypeField field,
        string code)
    {
        var koha = new FakeMemberTypeKoha();

        var result = await ExecuteAsync(koha, RequestWithout(field));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.add", result.Error.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_05_answers_a_malformed_body_with_invalid_request_and_does_not_call_koha()
    {
        var koha = new FakeMemberTypeKoha();

        var result = await ExecuteAsync(koha, AddMemberTypeRequest.Malformed);

        Assert.Equal("member_types.invalid_request", result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        var koha = new FakeMemberTypeKoha();

        var result = await ExecuteAsync(koha, Request(bookLimit: "0", loanDays: "0"));

        Assert.Equal("member_types.invalid_book_limit", result.Error!.Definition.Code);
    }

    [Theory]
    [InlineData("Gold", "Gold")]
    [InlineData("Gold", "gOLD")]
    [InlineData("Gold", "  Gold  ")]
    [InlineData("  Gold ", "Gold")]
    public async Task Behavior_004_08_answers_409_for_a_name_that_a_member_type_already_has_and_sends_nothing_after_the_read(
        string existing,
        string name)
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("GOLD", existing, 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.Equal("member_types.name_taken", result.Error!.Definition.Code);
        Assert.Equal("member_types.add", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_08_does_not_count_a_staff_category_with_the_same_name()
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("S", "Staff", 0m, IsStaff: true));

        var result = await ExecuteAsync(koha, Request(name: "Staff"));

        Assert.True(result.IsSuccess);
        Assert.Equal("STAFF", result.Value.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_004_08_counts_the_code_of_a_category_without_a_name_as_its_name(string? missing)
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("GOLD", missing, 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: "gold"));

        Assert.Equal("member_types.name_taken", result.Error!.Definition.Code);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<string, string[], string> Codes => new()
    {
        { "3-book member", [], "3BOOKMEMBE" },
        { "Gold", [], "GOLD" },
        { "会员", [], "TYPE" },
        { "Gold", ["GOLD"], "GOLD2" },
        { "Gold", ["gold", "GOLD2"], "GOLD3" },
        { "3-book member", ["3BOOKMEMBE"], "3BOOKMEMB2" },
        { "Gold", ["GOLD", "GOLD2", "GOLD3", "GOLD4", "GOLD5", "GOLD6", "GOLD7", "GOLD8", "GOLD9"], "GOLD10" },
        {
            "3-book member",
            ["3BOOKMEMBE", "3BOOKMEMB2", "3BOOKMEMB3", "3BOOKMEMB4", "3BOOKMEMB5", "3BOOKMEMB6", "3BOOKMEMB7", "3BOOKMEMB8", "3BOOKMEMB9"],
            "3BOOKMEM10"
        },
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task Behavior_004_09_derives_the_code_from_the_name_and_the_codes_that_koha_holds(
        string name,
        string[] existing,
        string expected)
    {
        var koha = new FakeMemberTypeKoha([.. existing.Select(code => new PatronCategory(code, $"Type {code}", 0m, IsStaff: false))]);

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Id);
        Assert.Equal(["categories", $"create {expected}", $"set {expected}"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_09_counts_the_code_of_a_staff_category_as_taken()
    {
        var koha = new FakeMemberTypeKoha(new PatronCategory("GOLD", "Staff", 0m, IsStaff: true));

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal("GOLD2", result.Value!.Id);
    }

    public static TheoryData<ListOutcome, string> ReadFailures => new()
    {
        { ListOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { ListOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { ListOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public async Task Behavior_004_10_a_failure_of_the_read_gives_its_error_and_neither_write_is_sent(ListOutcome outcome, string code)
    {
        var koha = new FakeMemberTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await ExecuteAsync(koha, Request());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.add", result.Error.Operation);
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
    public async Task Behavior_004_10_a_failure_of_the_create_gives_its_error_and_the_rules_are_not_sent(
        MemberTypeWriteOutcome outcome,
        string code)
    {
        var koha = new FakeMemberTypeKoha { Created = outcome };

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.add", result.Error.Operation);
        Assert.Equal(["categories", "create GOLD"], koha.Calls);
    }

    [Theory]
    [MemberData(nameof(WriteFailures))]
    public async Task Behavior_004_10_a_failure_of_the_rules_after_the_create_gives_its_error(
        MemberTypeWriteOutcome outcome,
        string code)
    {
        var koha = new FakeMemberTypeKoha { Set = outcome };

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("member_types.add", result.Error.Operation);
        Assert.Equal(["categories", "create GOLD", "set GOLD"], koha.Calls);
    }

    private static Task<ApplicationResult<MemberTypeResponse>> ExecuteAsync(FakeMemberTypeKoha koha, AddMemberTypeRequest request) =>
        new AddMemberTypeUseCase(koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static AddMemberTypeRequest Request(
        string? name = "3-book member",
        string? bookLimit = "3",
        string? enrolmentFee = "30",
        string? membershipMonths = "12",
        string? loanDays = "21",
        string? renewals = "2",
        string? renewalDays = "14",
        string? finePerDay = "0.5") =>
        new(name, bookLimit, enrolmentFee, membershipMonths, loanDays, renewals, renewalDays, finePerDay);

    private static AddMemberTypeRequest RequestWithout(MemberTypeField field) => field switch
    {
        MemberTypeField.Name => Request(name: null),
        MemberTypeField.BookLimit => Request(bookLimit: null),
        MemberTypeField.EnrolmentFee => Request(enrolmentFee: null),
        MemberTypeField.MembershipMonths => Request(membershipMonths: null),
        MemberTypeField.LoanDays => Request(loanDays: null),
        MemberTypeField.Renewals => Request(renewals: null),
        MemberTypeField.RenewalDays => Request(renewalDays: null),
        MemberTypeField.FinePerDay => Request(finePerDay: null),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
}
