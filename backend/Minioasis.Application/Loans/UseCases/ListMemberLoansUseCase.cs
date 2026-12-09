using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Lists a member's current loans (brief 007, part 3, rules 7 to 10). When Koha's read fails, nothing is returned in
/// part.
/// </summary>
internal sealed class ListMemberLoansUseCase(IListMemberLoansGateway gateway, TimeProvider timeProvider) : IListMemberLoansUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<MemberLoansResponse>> ExecuteAsync(
        ListMemberLoansRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MemberId.TryCreate(request.MemberId, out var memberId))
        {
            return Failure(MemberErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var result = await gateway.ListMemberLoansAsync(memberId, cancellationToken);
        if (result.IsListed)
        {
            var now = timeProvider.GetUtcNow();
            return ApplicationResult<MemberLoansResponse>.Success(
                new MemberLoansResponse([.. LoanRules.Ordered(result.Loans).Select(loan => LoanRules.ToResponse(loan, now))]));
        }

        return result.Outcome switch
        {
            ListMemberLoansOutcome.MemberNotFound => Failure(
                MemberErrorDefinitions.NotFound,
                new Dictionary<string, string> { ["id"] = memberId.ToString() }),
            ListMemberLoansOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            ListMemberLoansOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            ListMemberLoansOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<MemberLoansResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<MemberLoansResponse>.Failure(new ApplicationError(definition, LoanOperationNames.List, metadata));
}
