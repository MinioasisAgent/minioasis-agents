using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Errors;
using Minioasis.Application.LostLoans.Requests;
using Minioasis.Application.LostLoans.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.LostLoans.UseCases;

/// <summary>
/// Marks a patron's loan of one book lost (brief 039, part 3): the patron owes the loan's lost charge, the loan ends,
/// and the copy is lost.
/// </summary>
/// <remarks>
/// Both ids are checked without a call to Koha (rule 1). The reads come first: the patron, the patron's current loans
/// with each copy's price (rules 2 and 3), the title's holds (rule 4), and the patron's <c>LOST</c> charges of the loan.
/// Then the writes run in the order of decision 3, each sent one time (rule 5): the charge (A), skipped when the loan
/// already has one, so that a repeat after a failure does not charge twice; the return (B); and the lost status (C). A
/// failure of Koha at any step stops the sequence and travels to Api as <see cref="KohaFailedException"/>, which Api
/// masks (brief 001). Part 5 of the brief says how staff repair a sequence that stopped half-way.
/// </remarks>
public sealed class MarkLoanLostUseCase(
    IGetPatronGateway patronGateway,
    IListPatronLoansGateway loansGateway,
    ILostLoanGateway lostLoans,
    LostBookCharge lostCharge) : IUseCase<MarkLoanLostRequest, LoanMarkedLostResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<LoanMarkedLostResponse>> ExecuteAsync(
        MarkLoanLostRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        if (!ItemId.TryCreate(request.ItemId, out var itemId))
        {
            return Failure(LostLoanErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return PatronNotFound(patronId);
        }

        var loans = await loansGateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (loans is null)
        {
            return PatronNotFound(patronId);
        }

        var loan = loans.FirstOrDefault(current => current.ItemId == itemId);
        if (loan is null)
        {
            return Failure(LostLoanErrorDefinitions.NotOnLoan, NoMetadata);
        }

        if (lostCharge.For(loan.Price) is not { } amount)
        {
            return Failure(LostLoanErrorDefinitions.NoPrice, NoMetadata);
        }

        // Koha's item always belongs to a title; a loan without one is an answer of Koha that cannot be used, and
        // nothing is written.
        if (loan.BibliographicRecordId is not { } titleNumber || !TitleId.TryCreate(titleNumber, out var titleId))
        {
            return Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata);
        }

        var holds = await lostLoans.ListTitleHoldsAsync(titleId, cancellationToken);
        if (holds.Any(hold => hold.Status is null && !hold.Suspended))
        {
            return Failure(LostLoanErrorDefinitions.Reserved, NoMetadata);
        }

        var charges = await lostLoans.ListLostChargesAsync(patronId, loan.LoanId, cancellationToken);
        if (charges.Count == 0)
        {
            await lostLoans.AddLostChargeAsync(patronId, loan.LoanId, itemId, amount, cancellationToken);
        }

        await lostLoans.ReturnCopyAsync(itemId, cancellationToken);
        await lostLoans.MarkCopyLostAsync(titleId, itemId, cancellationToken);
        return ApplicationResult<LoanMarkedLostResponse>.Success(new LoanMarkedLostResponse(itemId.ToString()));
    }

    private static ApplicationResult<LoanMarkedLostResponse> PatronNotFound(PatronId patronId) =>
        Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    private static ApplicationResult<LoanMarkedLostResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanMarkedLostResponse>.Failure(new ApplicationError(definition, metadata));
}
