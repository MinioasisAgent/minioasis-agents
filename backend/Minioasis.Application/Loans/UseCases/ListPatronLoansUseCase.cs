using Minioasis.Application.Fines.Models;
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
/// allows (brief 021, rule 10), and whether each copy counts as lost (brief 031, rule 5). When any of Koha's reads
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
    LateLoanEstimator estimator,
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
            var (lost, error) = await LostLoansAsync(result.Loans, patron.Patron.PatronTypeId, now, cancellationToken);
            if (error is not null)
            {
                return Failure(error, NoMetadata);
            }

            return ApplicationResult<PatronLoansResponse>.Success(new PatronLoansResponse(
                [.. LoanRules.Ordered(result.Loans).Select(loan => LoanRules.ToResponse(loan, now, lost!.Contains(loan.LoanId)))],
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

    /// <summary>
    /// The loans whose copy counts as lost (brief 031, rule 5). Only a late loan of a copy with a price can count, and
    /// only then are the estimate's reads made. A patron without a type has no fine rules, so none of its loans counts.
    /// </summary>
    private async Task<(HashSet<LoanId>? Lost, ApplicationErrorDefinition? Error)> LostLoansAsync(
        IReadOnlyList<CurrentLoan> loans,
        string? patronTypeCode,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<CurrentLoan> candidates = [.. loans.Where(loan => loan.Price > 0 && FineEstimateRules.IsLate(loan.DueAt, now))];
        if (candidates.Count == 0 || patronTypeCode is null)
        {
            return ([], null);
        }

        var (estimates, error) = await estimator.EstimateAsync(
            patronTypeCode,
            [.. candidates.Select(loan => new LateLoan(loan.DueAt, loan.Price))],
            now,
            cancellationToken);
        return error is not null
            ? (null, error)
            : ([.. candidates.Zip(estimates!).Where(pair => pair.Second.CountsAsLost).Select(pair => pair.First.LoanId)], null);
    }

    private static ApplicationResult<PatronLoansResponse> PatronNotFound(PatronId patronId) =>
        Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    private static ApplicationResult<PatronLoansResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronLoansResponse>.Failure(new ApplicationError(definition, LoanOperationNames.List, metadata));
}
