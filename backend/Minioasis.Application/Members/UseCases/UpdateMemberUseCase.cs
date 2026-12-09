using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Edits a member (brief 009, part 3): checks the Koha number and every field as add member does, then the member type
/// and the group against Koha's lists, reads the patron, answers "not found" for a patron of a category of the type
/// "Staff", and only then changes the member.
/// </summary>
internal sealed class UpdateMemberUseCase(
    IListPatronCategoriesGateway categories,
    IListMemberGroupsGateway groups,
    IUpdateMemberGateway members) : IUpdateMemberUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<UpdateMemberResponse>> ExecuteAsync(
        UpdateMemberRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MemberId.TryCreate(request.Id, out var memberId))
        {
            return Failure(MemberErrorDefinitions.InvalidIdentifier);
        }

        if (!NewMember.TryCreate(request.Fields, out var member, out var invalid))
        {
            return Failure(invalid);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        if (!MemberListRules.MemberTypes(categoryList.Entries)
            .Any(category => string.Equals(category.Code, member.MemberTypeId, StringComparison.Ordinal)))
        {
            return Failure(MemberErrorDefinitions.InvalidMemberType);
        }

        var groupList = await groups.ListMemberGroupsAsync(cancellationToken);
        if (!groupList.IsListed)
        {
            return Failure(ListRules.ErrorOf(groupList.Outcome));
        }

        if (!groupList.Entries.Any(group => string.Equals(group.Code, member.GroupId, StringComparison.Ordinal)))
        {
            return Failure(MemberErrorDefinitions.InvalidGroup);
        }

        var stored = await members.ReadMemberAsync(memberId, cancellationToken);
        if (!stored.IsFound)
        {
            return Failure(ErrorOf(stored.Outcome), memberId);
        }

        // Rule 4: a patron of a category of the type "Staff", such as the service account, is not a member.
        if (categoryList.Entries.Any(category =>
            category.IsStaff && string.Equals(category.Code, stored.Member.CategoryCode, StringComparison.Ordinal)))
        {
            return Failure(MemberErrorDefinitions.NotFound, memberId);
        }

        var updated = await members.UpdateMemberAsync(memberId, member, stored.Member.LibraryCode, cancellationToken);
        return updated == UpdateMemberOutcome.Updated
            ? ApplicationResult<UpdateMemberResponse>.Success(new UpdateMemberResponse(memberId.ToString()))
            : Failure(ErrorOf(updated), memberId);
    }

    private static ApplicationErrorDefinition ErrorOf(GetMemberOutcome outcome) => outcome switch
    {
        GetMemberOutcome.NotFound => MemberErrorDefinitions.NotFound,
        GetMemberOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        GetMemberOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        GetMemberOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationErrorDefinition ErrorOf(UpdateMemberOutcome outcome) => outcome switch
    {
        UpdateMemberOutcome.IcAlreadyRegistered => MemberErrorDefinitions.IcAlreadyRegistered,
        UpdateMemberOutcome.NotFound => MemberErrorDefinitions.NotFound,
        UpdateMemberOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        UpdateMemberOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        UpdateMemberOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<UpdateMemberResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<UpdateMemberResponse>.Failure(new ApplicationError(definition, MemberOperationNames.Update, NoMetadata));

    /// <summary>"Not found" names the number in its detail (brief 003, part 3); the other errors carry no metadata.</summary>
    private static ApplicationResult<UpdateMemberResponse> Failure(ApplicationErrorDefinition definition, MemberId memberId) =>
        definition == MemberErrorDefinitions.NotFound
            ? ApplicationResult<UpdateMemberResponse>.Failure(new ApplicationError(
                definition,
                MemberOperationNames.Update,
                new Dictionary<string, string> { ["id"] = memberId.ToString() }))
            : Failure(definition);
}
