using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Lists a patron's current loans (brief 007, part 3, rules 7 to 10) with the number of renewals that the patron's type
/// allows (brief 021, rule 10), and whether each copy counts as lost (brief 037, rule 4). When any of Koha's reads
/// fails, nothing is returned in part.
/// </summary>
/// <remarks>
/// The patron is read first, for the patron's type and to answer <c>patrons.not_found</c> (brief 021, rule 10). A
/// patron without a type has no renewal rule to read, so its number of renewals is <c>null</c>.
/// </remarks>
public sealed class ListPatronLoansUseCase(
    IGetPatronGateway patronGateway,
    IGetRenewalsAllowedGateway renewalsGateway,
    IListPatronLoansGateway loansGateway,
    LostLoanReader lostLoans,
    TimeProvider timeProvider) : IUseCase<ListPatronLoansRequest, PatronLoansResponse>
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

        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (!patron.IsFound)
        {
            return patron.Outcome switch
            {
                GetPatronOutcome.NotFound => PatronNotFound(patronId),
                GetPatronOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
                GetPatronOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
                GetPatronOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
            };
        }

        int? renewalsAllowed = null;
        if (patron.Patron.PatronTypeId is { } patronTypeCode)
        {
            var renewals = await renewalsGateway.GetRenewalsAllowedAsync(patronTypeCode, cancellationToken);
            if (!renewals.IsRead)
            {
                return renewals.Outcome switch
                {
                    GetRenewalsAllowedOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
                    GetRenewalsAllowedOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
                    GetRenewalsAllowedOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
                    _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {renewals.Outcome}."),
                };
            }

            renewalsAllowed = renewals.RenewalsAllowed;
        }

        var result = await loansGateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (result.IsListed)
        {
            var now = timeProvider.GetUtcNow();
            var (lost, error) = await lostLoans.ReadAsync(
                patronId,
                [.. result.Loans.Where(loan => loan.Price > 0 && LoanRules.IsOverdue(loan, now)).Select(loan => (loan.LoanId.Value, loan.Price))],
                cancellationToken);
            if (error is not null)
            {
                return Failure(error, NoMetadata);
            }

            return ApplicationResult<PatronLoansResponse>.Success(new PatronLoansResponse(
                [.. LoanRules.Ordered(result.Loans).Select(loan => LoanRules.ToResponse(loan, now, lost!.Contains(loan.LoanId.Value)))],
                renewalsAllowed));
        }

        return result.Outcome switch
        {
            ListPatronLoansOutcome.PatronNotFound => PatronNotFound(patronId),
            ListPatronLoansOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            ListPatronLoansOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            ListPatronLoansOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<PatronLoansResponse> PatronNotFound(PatronId patronId) =>
        Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    private static ApplicationResult<PatronLoansResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronLoansResponse>.Failure(new ApplicationError(definition, LoanOperationNames.List, metadata));
}
