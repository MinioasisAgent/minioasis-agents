using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Renewals.UseCases;

/// <summary>
/// The steps that both renewal operations of brief 021, part 3, take once the request has passed its checks.
/// </summary>
/// <remarks>
/// The patron is read first; a terminated patron, an expired membership, and a patron who owes at least the deposit
/// renew nothing (rule 2; brief 030, rule 3). The barcode, when given, is matched exactly (rule 3). The loan must be one
/// of the patron's current loans (rule 5), and it must not be overdue (rule 4). Only then does the gateway make the one
/// write, which is never repeated (rule 11; EX-010).
/// </remarks>
public sealed class LoanRenewal(
    IGetPatronGateway patronGateway,
    PatronStanding standing,
    IFindItemByBarcodeGateway itemGateway,
    IListPatronLoansGateway loansGateway,
    IRenewLoanGateway renewalGateway,
    TimeProvider timeProvider)
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    /// <summary>
    /// Renews the patron's loan of the book named by <paramref name="itemId"/>, or of the book found by
    /// <paramref name="barcode"/> when that is given.
    /// </summary>
    internal async Task<ApplicationResult<LoanResponse>> RenewAsync(
        PatronId patronId,
        ItemId? itemId,
        Barcode? barcode,
        string operation,
        CancellationToken cancellationToken)
    {
        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return PatronNotFound(patronId, operation);
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, operation, refusalMetadata);
        }

        if (patron.Expired)
        {
            return Failure(RenewalErrorDefinitions.PatronExpired, operation);
        }

        if (barcode is not null)
        {
            itemId = await itemGateway.FindItemByBarcodeAsync(barcode, cancellationToken);
            if (itemId is null)
            {
                return Failure(
                    RenewalErrorDefinitions.BookNotFound,
                    operation,
                    new Dictionary<string, string> { ["barcode"] = barcode.Value });
            }
        }

        var loans = await loansGateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (loans is null)
        {
            return PatronNotFound(patronId, operation);
        }

        var loan = loans.FirstOrDefault(current => current.ItemId == itemId);
        if (loan is null)
        {
            return Failure(RenewalErrorDefinitions.NotOnLoan, operation);
        }

        if (LoanRules.IsOverdue(loan, timeProvider.GetUtcNow()))
        {
            return Failure(RenewalErrorDefinitions.Overdue, operation);
        }

        var result = await renewalGateway.RenewLoanAsync(loan.LoanId, cancellationToken);
        if (result.IsRenewed)
        {
            var renewed = loan with
            {
                DueAt = result.Loan.DueAt,
                Renewals = result.Loan.Renewals
            };
            // Only a loan that is not overdue is renewed, and its new due date is not earlier, so its copy does not
            // count as lost (brief 037, rule 4).
            return ApplicationResult<LoanResponse>.Success(LoanRules.ToResponse(renewed, timeProvider.GetUtcNow(), lost: false));
        }

        return result.Outcome switch
        {
            RenewLoanOutcome.NotOnLoan => Failure(RenewalErrorDefinitions.NotOnLoan, operation),
            RenewLoanOutcome.LimitReached => Failure(RenewalErrorDefinitions.LimitReached, operation),
            RenewLoanOutcome.Reserved => Failure(RenewalErrorDefinitions.Reserved, operation),
            RenewLoanOutcome.Overdue => Failure(RenewalErrorDefinitions.Overdue, operation),
            RenewLoanOutcome.PatronBlocked => Failure(RenewalErrorDefinitions.PatronBlocked, operation),
            RenewLoanOutcome.PatronOwes => Failure(RenewalErrorDefinitions.PatronOwes, operation),
            RenewLoanOutcome.TooSoon => Failure(RenewalErrorDefinitions.TooSoon, operation),
            RenewLoanOutcome.Refused => Failure(
                RenewalErrorDefinitions.Refused,
                operation,
                new Dictionary<string, string> { ["reason"] = result.Reason! }),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<LoanResponse> PatronNotFound(PatronId patronId, string operation) =>
        Failure(PatronErrorDefinitions.NotFound, operation, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    /// <summary>The failure of <paramref name="operation"/>, without metadata.</summary>
    internal static ApplicationResult<LoanResponse> Failure(ApplicationErrorDefinition definition, string operation) =>
        Failure(definition, operation, NoMetadata);

    private static ApplicationResult<LoanResponse> Failure(
        ApplicationErrorDefinition definition,
        string operation,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanResponse>.Failure(new ApplicationError(definition, operation, metadata));
}
