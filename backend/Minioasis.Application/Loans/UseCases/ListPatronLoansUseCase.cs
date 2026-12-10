using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Lists a patron's current loans (brief 007, part 3, rules 7 to 10). When Koha's read fails, nothing is returned in
/// part.
/// </summary>
internal sealed class ListPatronLoansUseCase(IListPatronLoansGateway gateway, TimeProvider timeProvider) : IListPatronLoansUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<PatronLoansResponse>> ExecuteAsync(
        ListPatronLoansRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var result = await gateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (result.IsListed)
        {
            var now = timeProvider.GetUtcNow();
            return ApplicationResult<PatronLoansResponse>.Success(
                new PatronLoansResponse([.. LoanRules.Ordered(result.Loans).Select(loan => LoanRules.ToResponse(loan, now))]));
        }

        return result.Outcome switch
        {
            ListPatronLoansOutcome.PatronNotFound => Failure(
                PatronErrorDefinitions.NotFound,
                new Dictionary<string, string> { ["id"] = patronId.ToString() }),
            ListPatronLoansOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            ListPatronLoansOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            ListPatronLoansOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<PatronLoansResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronLoansResponse>.Failure(new ApplicationError(definition, LoanOperationNames.List, metadata));
}
