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
/// Adds a member (brief 003, part 3): checks every field, then the member type and the group against Koha's lists,
/// creates the member, and records the payment of the enrolment fee when the member type has one.
/// </summary>
internal sealed class AddMemberUseCase(
    IListPatronCategoriesGateway categories,
    IListMemberGroupsGateway groups,
    IAddMemberGateway members) : IAddMemberUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<AddMemberResponse>> ExecuteAsync(
        AddMemberRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NewMember.TryCreate(request, out var member, out var invalid))
        {
            return Failure(invalid);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        var memberType = MemberListRules.MemberTypes(categoryList.Entries)
            .FirstOrDefault(category => string.Equals(category.Code, member.MemberTypeId, StringComparison.Ordinal));
        if (memberType is null)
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

        var created = await members.AddMemberAsync(member, cancellationToken);
        if (!created.IsAdded)
        {
            return Failure(ErrorOf(created.Outcome));
        }

        var payment = memberType.EnrolmentFee > 0
            ? await members.RecordEnrolmentFeePaymentAsync(created.Member.Id, memberType.EnrolmentFee, cancellationToken)
            : EnrolmentFeePayment.None;

        return ApplicationResult<AddMemberResponse>.Success(new AddMemberResponse(
            created.Member.Id.ToString(),
            created.Member.CardNumber,
            created.Member.FirstName,
            created.Member.LastName,
            memberType.EnrolmentFee,
            payment));
    }

    private static ApplicationErrorDefinition ErrorOf(AddMemberOutcome outcome) => outcome switch
    {
        AddMemberOutcome.IcAlreadyRegistered => MemberErrorDefinitions.IcAlreadyRegistered,
        AddMemberOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        AddMemberOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        AddMemberOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<AddMemberResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<AddMemberResponse>.Failure(new ApplicationError(definition, MemberOperationNames.Add, NoMetadata));
}
