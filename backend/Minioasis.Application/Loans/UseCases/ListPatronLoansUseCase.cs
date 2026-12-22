using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Lists a patron's current loans (brief 007, part 3, rules 7 to 10) with the number of renewals that the patron's type
/// allows (brief 021, rule 10), whether each copy counts as lost (brief 051, rule 4), and what the patron owes when staff
/// mark it lost (brief 039, part 3). When any of Koha's reads
/// fails, nothing is returned in part.
/// </summary>
/// <remarks>
/// The patron is read first, for the patron's type and to answer <c>patrons.not_found</c> (brief 021, rule 10). A
/// patron without a type has no renewal rule to read, so its number of renewals is <c>null</c>, and no fine cap. The
/// circulation rules are read for the fine cap of the patron's type only when a loan is overdue.
/// </remarks>
public sealed class ListPatronLoansUseCase(
    IGetPatronGateway patronGateway,
    IGetRenewalsAllowedGateway renewalsGateway,
    IListPatronLoansGateway loansGateway,
    LostLoanReader lostLoans,
    LostBookCharge lostCharge,
    TimeProvider timeProvider) : IUseCase<ListPatronLoansRequest, PatronLoansResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<PatronLoansResponse>> ExecuteAsync(
        ListPatronLoansRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return PatronNotFound(patronId);
        }

        var renewalsAllowed = patron.PatronTypeId is { } patronTypeCode
            ? await renewalsGateway.GetRenewalsAllowedAsync(patronTypeCode, cancellationToken)
            : null;

        var loans = await loansGateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (loans is null)
        {
            return PatronNotFound(patronId);
        }

        var now = timeProvider.GetUtcNow();
        List<(int, decimal?)> overdue =
            [.. loans.Where(loan => LoanRules.IsOverdue(loan, now)).Select(loan => (loan.LoanId.Value, loan.Price))];
        decimal? fineCap = null;
        if (overdue.Count > 0 && patron.PatronTypeId is { } typeCode
            && (await lostLoans.ReadFineCapsAsync(cancellationToken)).TryGetValue(typeCode, out var cap))
        {
            fineCap = cap;
        }

        var lost = await lostLoans.ReadAsync(patronId, fineCap, overdue, cancellationToken);
        return ApplicationResult<PatronLoansResponse>.Success(new PatronLoansResponse(
            [.. LoanRules.Ordered(loans).Select(loan => LoanRules.ToResponse(loan, now, lost.Contains(loan.LoanId.Value), lostCharge))],
            renewalsAllowed));
    }

    private static ApplicationResult<PatronLoansResponse> PatronNotFound(PatronId patronId) =>
        Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    private static ApplicationResult<PatronLoansResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronLoansResponse>.Failure(new ApplicationError(definition, metadata));
}
