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
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Checks out a book to a patron by the book's barcode (brief 007, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The patron is read first, because Koha's availability
/// request answers 500 for a patron that does not exist (rule 2). A terminated patron, and a patron who owes at least
/// the deposit, are refused before anything is written (brief 030, rule 3). The gateway then makes the one write,
/// which is never repeated (part 5; EX-010).
/// </remarks>
public sealed class CheckOutBookUseCase(
    IGetPatronGateway patronGateway,
    PatronStanding standing,
    ICheckOutBookGateway checkOutGateway,
    TimeProvider timeProvider) : IUseCase<CheckOutBookRequest, LoanResponse>
{
    private const string ReasonSeparator = ", ";

    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<LoanResponse>> ExecuteAsync(CheckOutBookRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.Barcode is null)
        {
            return Failure(LoanErrorDefinitions.InvalidRequest);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(LoanErrorDefinitions.InvalidBarcode);
        }

        var patron = await patronGateway.GetPatronAsync(patronId, cancellationToken);
        if (!patron.IsFound)
        {
            return patron.Outcome switch
            {
                GetPatronOutcome.NotFound => Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() }),
                GetPatronOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
                GetPatronOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
                GetPatronOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
            };
        }

        var (refusal, refusalMetadata) = await standing.RefusalAsync(patronId, patron.Patron, cancellationToken);
        if (refusal is not null)
        {
            return Failure(refusal, refusalMetadata);
        }

        var result = await checkOutGateway.CheckOutBookAsync(patronId, barcode, cancellationToken);
        if (result.IsCheckedOut)
        {
            // A new loan is not late, so its copy does not count as lost (brief 031, rule 5).
            return ApplicationResult<LoanResponse>.Success(LoanRules.ToResponse(result.Loan, timeProvider.GetUtcNow(), lost: false));
        }

        return result.Outcome switch
        {
            CheckOutBookOutcome.ItemNotFound => Failure(LoanErrorDefinitions.ItemNotFound, new Dictionary<string, string> { ["barcode"] = barcode.Value }),
            CheckOutBookOutcome.AlreadyOnLoan => Failure(LoanErrorDefinitions.AlreadyOnLoan),
            CheckOutBookOutcome.PatronExpired => Failure(LoanErrorDefinitions.PatronExpired),
            CheckOutBookOutcome.PatronBlocked => Failure(LoanErrorDefinitions.PatronBlocked),
            CheckOutBookOutcome.PatronOwes => Failure(LoanErrorDefinitions.PatronOwes),
            CheckOutBookOutcome.TooMany => Failure(LoanErrorDefinitions.TooMany),
            CheckOutBookOutcome.OnLoanToAnother => Failure(LoanErrorDefinitions.OnLoanToAnother),
            CheckOutBookOutcome.Reserved => Failure(LoanErrorDefinitions.Reserved),
            CheckOutBookOutcome.NotForLoan => Failure(LoanErrorDefinitions.NotForLoan),
            CheckOutBookOutcome.Refused => Failure(LoanErrorDefinitions.Refused, Reasons(result.Reasons)),
            CheckOutBookOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
            CheckOutBookOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
            CheckOutBookOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    /// <summary>
    /// Koha's codes, joined by ", ", as the value of <c>{reasons}</c> (rules 4 and 6). When Koha named none, the value
    /// is left out, so that the message's default text, "no reason given", fills the placeholder.
    /// </summary>
    private static IReadOnlyDictionary<string, string> Reasons(IReadOnlyList<string> reasons) =>
        reasons.Count == 0
            ? NoMetadata
            : new Dictionary<string, string> { ["reasons"] = string.Join(ReasonSeparator, reasons) };

    private static ApplicationResult<LoanResponse> Failure(ApplicationErrorDefinition definition) => Failure(definition, NoMetadata);

    private static ApplicationResult<LoanResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanResponse>.Failure(new ApplicationError(definition, LoanOperationNames.CheckOut, metadata));
}
