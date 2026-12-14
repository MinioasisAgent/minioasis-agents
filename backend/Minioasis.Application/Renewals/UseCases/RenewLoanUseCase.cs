using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Renewals.UseCases;

/// <summary>
/// Renews a patron's loan of one book, named by its item number or found by its barcode (brief 021, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The patron is read first; a terminated patron, an expired
/// membership, and a patron who owes at least the deposit renew nothing (rule 2; brief 030, rule 3). The barcode, when given, is matched exactly (rule 3). The loan must be one of the patron's current
/// loans (rule 5), and it must not be overdue (rule 4). Only then does the gateway make the one write, which is never
/// repeated (rule 11; EX-010).
/// </remarks>
internal sealed class RenewLoanUseCase(
    IGetPatronGateway patronGateway,
    PatronStanding standing,
    IFindItemByBarcodeGateway itemGateway,
    IListPatronLoansGateway loansGateway,
    IRenewLoanGateway renewalGateway,
    TimeProvider timeProvider) : IRenewLoanUseCase, IRenewLoanByBarcodeUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        const string operation = RenewalOperationNames.Renew;
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Task.FromResult(Failure(PatronErrorDefinitions.InvalidIdentifier, operation));
        }

        if (!ItemId.TryCreate(request.ItemId, out var itemId))
        {
            return Task.FromResult(Failure(RenewalErrorDefinitions.InvalidIdentifier, operation));
        }

        return RenewAsync(patronId, new Book(itemId, null), operation, cancellationToken);
    }

    public Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanByBarcodeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        const string operation = RenewalOperationNames.RenewByBarcode;
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Task.FromResult(Failure(PatronErrorDefinitions.InvalidIdentifier, operation));
        }

        if (request.Barcode is null)
        {
            return Task.FromResult(Failure(RenewalErrorDefinitions.InvalidRequest, operation));
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Task.FromResult(Failure(RenewalErrorDefinitions.InvalidBarcode, operation));
        }

        return RenewAsync(patronId, new Book(null, barcode), operation, cancellationToken);
    }

    private async Task<ApplicationResult<LoanResponse>> RenewAsync(
        PatronId patronId,
        Book book,
        string operation,
        CancellationToken cancellationToken)
    {
        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (!patron.IsFound)
        {
            return patron.Outcome switch
            {
                GetPatronOutcome.NotFound => PatronNotFound(patronId, operation),
                GetPatronOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, operation),
                GetPatronOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, operation),
                GetPatronOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, operation),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
            };
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron.Patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, operation, refusalMetadata);
        }

        if (patron.Patron.Expired)
        {
            return Failure(RenewalErrorDefinitions.PatronExpired, operation);
        }

        var itemId = book.ItemId;
        if (book.Barcode is { } barcode)
        {
            var item = await itemGateway.FindItemByBarcodeAsync(barcode, cancellationToken);
            if (!item.IsFound)
            {
                return item.Outcome switch
                {
                    FindItemByBarcodeOutcome.NotFound => Failure(
                        RenewalErrorDefinitions.BookNotFound,
                        operation,
                        new Dictionary<string, string> { ["barcode"] = barcode.Value }),
                    FindItemByBarcodeOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, operation),
                    FindItemByBarcodeOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, operation),
                    FindItemByBarcodeOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, operation),
                    _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {item.Outcome}."),
                };
            }

            itemId = item.ItemId;
        }

        var loans = await loansGateway.ListPatronLoansAsync(patronId, cancellationToken);
        if (!loans.IsListed)
        {
            return loans.Outcome switch
            {
                ListPatronLoansOutcome.PatronNotFound => PatronNotFound(patronId, operation),
                ListPatronLoansOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, operation),
                ListPatronLoansOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, operation),
                ListPatronLoansOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, operation),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {loans.Outcome}."),
            };
        }

        var loan = loans.Loans.FirstOrDefault(current => current.ItemId == itemId);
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
            // count as lost (brief 031, rule 5).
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
            RenewLoanOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, operation),
            RenewLoanOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, operation),
            RenewLoanOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, operation),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<LoanResponse> PatronNotFound(PatronId patronId, string operation) =>
        Failure(PatronErrorDefinitions.NotFound, operation, new Dictionary<string, string> { ["id"] = patronId.ToString() });

    private static ApplicationResult<LoanResponse> Failure(ApplicationErrorDefinition definition, string operation) =>
        Failure(definition, operation, NoMetadata);

    private static ApplicationResult<LoanResponse> Failure(
        ApplicationErrorDefinition definition,
        string operation,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanResponse>.Failure(new ApplicationError(definition, operation, metadata));

    /// <summary>The book to renew: its item number from the route, or its barcode from the body.</summary>
    private sealed record Book(ItemId? ItemId, Barcode? Barcode);
}
