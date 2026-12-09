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

public sealed class UpdateMemberUseCaseTests
{
    private static readonly PatronCategory FreeType = new("M3", "3-book member", 0m, IsStaff: false);
    private static readonly PatronCategory StaffType = new("STAFF", "Staff", 0m, IsStaff: true);
    private static readonly GroupValue Family = new("FAMILY", "Family");

    private readonly FakeListPatronCategoriesGateway categories = new(FreeType, StaffType);
    private readonly FakeListMemberGroupsGateway groups = new(Family);
    private FakeUpdateMemberGateway members = Gateway(Stored("M3", "BRANCH2"));

    [Fact]
    public async Task Rule_009_5_changes_the_member_with_the_checked_fields_and_the_patrons_current_library()
    {
        var result = await ExecuteAsync("42", MemberRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(new UpdateMemberResponse("42"), result.Value);
        Assert.Equal(["read", "update"], members.Calls);
        Assert.Equal(42, members.ReadMemberId!.Value);
        Assert.Equal(42, members.UpdatedMemberId!.Value);
        Assert.Equal("BRANCH2", members.UpdatedLibraryCode);
        Assert.Equal("Mei Ling", members.UpdatedMember!.FirstName);
        Assert.Equal("900101011234", members.UpdatedMember.Ic);
        Assert.Equal(1, categories.Calls);
        Assert.Equal(1, groups.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_009_1_refuses_an_invalid_identifier_without_calling_koha(string? id)
    {
        var result = await ExecuteAsync(id, MemberRequests.Valid());

        AssertFailure(result, MemberErrorDefinitions.InvalidIdentifier);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Rule_009_1_checks_the_identifier_before_the_body()
    {
        var result = await ExecuteAsync("abc", AddMemberRequest.Malformed);

        AssertFailure(result, MemberErrorDefinitions.InvalidIdentifier);
    }

    [Fact]
    public async Task Rule_009_2_refuses_a_malformed_body_without_calling_koha()
    {
        var result = await ExecuteAsync("42", AddMemberRequest.Malformed);

        AssertFailure(result, MemberErrorDefinitions.InvalidRequest);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Rule_009_2_validates_the_body_as_an_add_request_without_calling_koha()
    {
        var result = await ExecuteAsync("42", MemberRequests.With(nameof(AddMemberRequest.Ic), SubmittedField.Absent));

        AssertFailure(result, MemberErrorDefinitions.InvalidIc);
        AssertNoKohaCall();
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("m3")]
    [InlineData("STAFF")]
    public async Task Rule_009_3_refuses_a_member_type_that_is_not_in_the_list_without_reading_the_patron(string memberType)
    {
        var result = await ExecuteAsync("42", MemberRequests.With(nameof(AddMemberRequest.MemberTypeId), SubmittedField.Of(memberType)));

        AssertFailure(result, MemberErrorDefinitions.InvalidMemberType);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("family")]
    public async Task Rule_009_3_refuses_a_group_that_is_not_in_the_list_without_reading_the_patron(string group)
    {
        var result = await ExecuteAsync("42", MemberRequests.With(nameof(AddMemberRequest.GroupId), SubmittedField.Of(group)));

        AssertFailure(result, MemberErrorDefinitions.InvalidGroup);
        Assert.Empty(members.Calls);
    }

    [Fact]
    public async Task Rule_009_4_a_patron_that_koha_does_not_have_is_not_found_and_nothing_is_written()
    {
        members = Gateway(StoredMemberGatewayResult.Failed(GetMemberOutcome.NotFound));

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        AssertFailure(result, MemberErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error.Metadata["id"]);
        Assert.Equal(["read"], members.Calls);
    }

    [Fact]
    public async Task Rule_009_4_a_patron_of_a_staff_category_is_not_found_and_nothing_is_written()
    {
        members = Gateway(Stored("STAFF", "BRANCH2"));

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        AssertFailure(result, MemberErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error.Metadata["id"]);
        Assert.Equal(["read"], members.Calls);
    }

    [Fact]
    public async Task Rule_009_4_a_patron_of_a_category_that_is_not_listed_is_changed()
    {
        members = Gateway(Stored("OLDTYPE", "BRANCH2"));

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(["read", "update"], members.Calls);
    }

    public static TheoryData<ListOutcome, string> ListFailures => new()
    {
        { ListOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { ListOutcome.InvalidResponse, "koha.invalid_response" },
        { ListOutcome.Unavailable, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(ListFailures))]
    public async Task A_failure_of_the_member_types_gives_its_error_and_nothing_is_written(ListOutcome outcome, string code)
    {
        var failing = new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome));

        var result = await new UpdateMemberUseCase(failing, groups, members)
            .ExecuteAsync(new UpdateMemberRequest("42", MemberRequests.Valid()), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.update", result.Error.Operation);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    [Theory]
    [MemberData(nameof(ListFailures))]
    public async Task A_failure_of_the_groups_gives_its_error_and_nothing_is_written(ListOutcome outcome, string code)
    {
        var failing = new FakeListMemberGroupsGateway(ListGatewayResult<GroupValue>.Failed(outcome));

        var result = await new UpdateMemberUseCase(categories, failing, members)
            .ExecuteAsync(new UpdateMemberRequest("42", MemberRequests.Valid()), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.update", result.Error.Operation);
        Assert.Empty(members.Calls);
    }

    [Theory]
    [InlineData(GetMemberOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetMemberOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetMemberOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failure_of_the_read_gives_its_error_and_nothing_is_written(GetMemberOutcome outcome, string code)
    {
        members = Gateway(StoredMemberGatewayResult.Failed(outcome));

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.update", result.Error.Operation);
        Assert.Empty(result.Error.Metadata);
        Assert.Equal(["read"], members.Calls);
    }

    [Theory]
    [InlineData(UpdateMemberOutcome.IcAlreadyRegistered, "members.ic_already_registered")]
    [InlineData(UpdateMemberOutcome.NotFound, "members.not_found")]
    [InlineData(UpdateMemberOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(UpdateMemberOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(UpdateMemberOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_009_7_each_outcome_of_the_change_gives_its_error(UpdateMemberOutcome outcome, string code)
    {
        members = Gateway(Stored("M3", "BRANCH2"), outcome);

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("members.update", result.Error.Operation);
        Assert.Equal(["read", "update"], members.Calls);
    }

    [Fact]
    public async Task Rule_009_7_an_ic_already_registered_is_a_conflict()
    {
        members = Gateway(Stored("M3", "BRANCH2"), UpdateMemberOutcome.IcAlreadyRegistered);

        var result = await ExecuteAsync("42", MemberRequests.Valid());

        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error!.Definition.Category);
    }

    private Task<ApplicationResult<UpdateMemberResponse>> ExecuteAsync(string? id, AddMemberRequest fields) =>
        new UpdateMemberUseCase(categories, groups, members)
            .ExecuteAsync(new UpdateMemberRequest(id, fields), TestContext.Current.CancellationToken);

    private void AssertNoKohaCall()
    {
        Assert.Equal(0, categories.Calls);
        Assert.Equal(0, groups.Calls);
        Assert.Empty(members.Calls);
    }

    private static void AssertFailure(ApplicationResult<UpdateMemberResponse> result, ApplicationErrorDefinition definition)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(definition, result.Error.Definition);
        Assert.Equal("members.update", result.Error.Operation);
    }

    private static StoredMemberGatewayResult Stored(string categoryCode, string libraryCode) =>
        StoredMemberGatewayResult.Found(new StoredMember(categoryCode, libraryCode));

    private static FakeUpdateMemberGateway Gateway(
        StoredMemberGatewayResult read,
        UpdateMemberOutcome write = UpdateMemberOutcome.Updated) => new(read, write);
}
