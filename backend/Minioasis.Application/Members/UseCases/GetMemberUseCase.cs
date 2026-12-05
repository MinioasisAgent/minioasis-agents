using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Gets one member's record by the member's Koha number.
/// </summary>
internal sealed class GetMemberUseCase(IGetMemberGateway gateway) : IGetMemberUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<GetMemberResponse>> ExecuteAsync(
        GetMemberRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MemberId.TryCreate(request.Id, out var memberId))
        {
            return Failure(MemberErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var result = await gateway.GetMemberAsync(memberId, cancellationToken);
        if (result.IsFound)
        {
            return ApplicationResult<GetMemberResponse>.Success(result.Member);
        }

        return result.Outcome switch
        {
            GetMemberOutcome.NotFound => Failure(
                MemberErrorDefinitions.NotFound,
                new Dictionary<string, string> { ["id"] = memberId.ToString() }),
            GetMemberOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            GetMemberOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            GetMemberOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<GetMemberResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<GetMemberResponse>.Failure(new ApplicationError(definition, MemberOperationNames.Get, metadata));
}
