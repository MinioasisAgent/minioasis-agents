using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.UseCases;

public sealed class AddMemberUseCaseTests
{
    private static readonly PatronCategory FreeType = new("M3", "3-book member", 0m, IsStaff: false);
    private static readonly PatronCategory PaidType = new("M5", "5-book member", 30m, IsStaff: false);
    private static readonly PatronCategory StaffType = new("STAFF", "Staff", 0m, IsStaff: true);
    private static readonly GroupValue Family = new("FAMILY", "Family");

    private readonly FakeListPatronCategoriesGateway categories = new(FreeType, PaidType, StaffType);
    private readonly FakeListMemberGroupsGateway groups = new(Family);
    private FakeAddMemberGateway members = new(Added(42, "1043", "Mei Ling", "Tan"));

    [Fact]
    public async Task Behavior_01_adds_a_member_of_a_type_without_a_fee_and_answers_with_the_member()
    {
        var result = await ExecuteAsync(MemberRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddMemberResponse("42", "1043", "Mei Ling", "Tan", 0m, EnrolmentFeePayment.None), result.Value);
        Assert.Equal(["add"], members.Calls);
        Assert.Equal("Mei Ling", members.LastMember!.FirstName);
        Assert.Equal("900101011234", members.LastMember.Ic);
    }

    [Fact]
    public async Task Behavior_08_takes_the_names_from_the_answer_of_the_create()
    {
        members = new FakeAddMemberGateway(Added(42, "1043", "Mei Ling", "TAN"));

        var result = await ExecuteAsync(MemberRequests.Valid());

        Assert.Equal("TAN", result.Value!.LastName);
    }

    [Fact]
    public async Task Behavior_26_sends_no_payment_when_the_fee_of_the_member_type_is_0()
    {
        var result = await ExecuteAsync(MemberRequests.Valid());

        Assert.Equal(EnrolmentFeePayment.None, result.Value!.EnrolmentFeePayment);
        Assert.Equal(0m, result.Value.EnrolmentFee);
        Assert.DoesNotContain("payment", members.Calls);
    }

    [Fact]
    public async Task Behavior_25_records_the_fee_of_the_member_type_once_after_the_create()
    {
        var result = await ExecuteAsync(WithMemberType("M5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(30m, result.Value.EnrolmentFee);
        Assert.Equal(EnrolmentFeePayment.Recorded, result.Value.EnrolmentFeePayment);
        Assert.Equal(["add", "payment"], members.Calls);
        Assert.Equal(42, members.PaymentMemberId!.Value);
        Assert.Equal(30m, members.PaymentAmount);
    }

    [Fact]
    public async Task Behavior_27_answers_with_the_member_when_the_payment_is_not_confirmed()
    {
        members = new FakeAddMemberGateway(Added(42, "1043", "Mei Ling", "Tan"), EnrolmentFeePayment.NotConfirmed);

        var result = await ExecuteAsync(WithMemberType("M5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddMemberResponse("42", "1043", "Mei Ling", "Tan", 30m, EnrolmentFeePayment.NotConfirmed), result.Value);
        Assert.Equal(["add", "payment"], members.Calls);
    }

    [Fact]
    public async Task Behavior_04_refuses_an_invalid_field_without_calling_koha()
    {
        var result = await ExecuteAsync(MemberRequests.With(nameof(AddMemberRequest.Mobile), SubmittedField.Absent));

        AssertFailure(result, MemberErrorDefinitions.InvalidMobile);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Behavior_05_refuses_an_unknown_member_type_with_an_invalid_gender_as_invalid_gender_without_calling_koha()
    {
        var request = WithMemberType("NOPE") with
        {
            Gender = SubmittedField.Of("x")
        };

        var result = await ExecuteAsync(request);

        AssertFailure(result, MemberErrorDefinitions.InvalidGender);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Behavior_06_finds_a_member_type_with_white_space_around_it_in_the_list()
    {
        var result = await ExecuteAsync(WithMemberType("  M5 "));

        Assert.True(result.IsSuccess);
        Assert.Equal("M5", members.LastMember!.MemberTypeId);
        Assert.Equal(30m, result.Value.EnrolmentFee);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("m3")]
    [InlineData("M")]
    public async Task Behavior_07_refuses_a_member_type_that_is_not_in_the_list_without_reading_the_groups(string memberType)
    {
        var result = await ExecuteAsync(WithMemberType(memberType));

        AssertFailure(result, MemberErrorDefinitions.InvalidMemberType);
        Assert.Equal(1, categories.Calls);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("family")]
    [InlineData("FAMIL")]
    public async Task Behavior_07_refuses_a_group_that_is_not_in_the_list(string group)
    {
        var result = await ExecuteAsync(MemberRequests.With(nameof(AddMemberRequest.GroupId), SubmittedField.Of(group)));

        AssertFailure(result, MemberErrorDefinitions.InvalidGroup);
        Assert.Equal(1, groups.Calls);
        Assert.Empty(members.Calls);
    }

    [Fact]
    public async Task Behavior_13_refuses_the_code_of_a_staff_category_as_the_member_type()
    {
        var result = await ExecuteAsync(WithMemberType("STAFF"));

        AssertFailure(result, MemberErrorDefinitions.InvalidMemberType);
        Assert.Empty(members.Calls);
    }

    public static TheoryData<ListOutcome, string> ListFailures => new()
    {
        { ListOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { ListOutcome.InvalidResponse, "koha.invalid_response" },
        { ListOutcome.Unavailable, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(ListFailures))]
    public async Task Behavior_12_a_failure_of_the_member_types_gives_its_error_and_nothing_is_created(ListOutcome outcome, string code)
    {
        var failing = new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome));

        var result = await new AddMemberUseCase(failing, groups, members)
            .ExecuteAsync(MemberRequests.Valid(), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.add", result.Error.Operation);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    [Theory]
    [MemberData(nameof(ListFailures))]
    public async Task Behavior_12_a_failure_of_the_groups_gives_its_error_and_nothing_is_created(ListOutcome outcome, string code)
    {
        var failing = new FakeListMemberGroupsGateway(ListGatewayResult<GroupValue>.Failed(outcome));

        var result = await new AddMemberUseCase(categories, failing, members)
            .ExecuteAsync(MemberRequests.Valid(), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.add", result.Error.Operation);
        Assert.Empty(members.Calls);
    }

    public static TheoryData<AddMemberOutcome, string> CreateFailures => new()
    {
        { AddMemberOutcome.IcAlreadyRegistered, "members.ic_already_registered" },
        { AddMemberOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { AddMemberOutcome.InvalidResponse, "koha.invalid_response" },
        { AddMemberOutcome.Unavailable, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(CreateFailures))]
    public async Task Behavior_08_and_27_each_outcome_of_the_create_gives_its_error_and_no_payment_is_sent(
        AddMemberOutcome outcome,
        string code)
    {
        members = new FakeAddMemberGateway(AddMemberGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(WithMemberType("M5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.add", result.Error.Operation);
        Assert.Empty(result.Error.Metadata);
        Assert.Equal(["add"], members.Calls);
    }

    [Fact]
    public async Task Behavior_09_a_duplicate_ic_is_a_conflict()
    {
        members = new FakeAddMemberGateway(AddMemberGatewayResult.Failed(AddMemberOutcome.IcAlreadyRegistered));

        var result = await ExecuteAsync(MemberRequests.Valid());

        Assert.Same(MemberErrorDefinitions.IcAlreadyRegistered, result.Error!.Definition);
        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error.Definition.Category);
    }

    private Task<ApplicationResult<AddMemberResponse>> ExecuteAsync(AddMemberRequest request) =>
        new AddMemberUseCase(categories, groups, members).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private void AssertNoKohaCall()
    {
        Assert.Equal(0, categories.Calls);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    private static void AssertFailure(ApplicationResult<AddMemberResponse> result, ApplicationErrorDefinition definition)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(definition, result.Error.Definition);
        Assert.Equal("members.add", result.Error.Operation);
    }

    private static AddMemberRequest WithMemberType(string code) =>
        MemberRequests.With(nameof(AddMemberRequest.MemberTypeId), SubmittedField.Of(code));

    private static AddMemberGatewayResult Added(int id, string cardNumber, string firstName, string lastName)
    {
        Assert.True(MemberId.TryCreate(id, out var memberId));
        return AddMemberGatewayResult.Added(new AddedMember(memberId, cardNumber, firstName, lastName));
    }
}
