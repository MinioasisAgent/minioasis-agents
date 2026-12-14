using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Shows what a patron owes, the unapplied credit (rule 2), and what the deferred charges owe (brief 030, step 7),
/// and estimates the fine of each late book (rule 7), at most the copy's price (brief 031, rule 6).
/// The fine rules, the system preference, and the closed days are read only when a loan is late. When a read fails,
/// nothing is returned in part.
/// </summary>
public sealed class GetPatronFinesUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    IListPatronLoansGateway loans,
    LateLoanEstimator estimator,
    TimeProvider timeProvider) : IUseCase<GetPatronFinesRequest, PatronFinesResponse>
{
    public async Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        GetPatronFinesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return Failure(FinesRules.ErrorOf(account.Outcome));
        }

        var loanList = await loans.ListPatronLoansAsync(patronId, cancellationToken);
        if (!loanList.IsListed)
        {
            return Failure(loanList.Outcome switch
            {
                ListPatronLoansOutcome.PatronNotFound => PatronErrorDefinitions.NotFound,
                ListPatronLoansOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                ListPatronLoansOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                ListPatronLoansOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {loanList.Outcome}."),
            }, patronId);
        }

        var now = timeProvider.GetUtcNow();
        List<CurrentLoan> late =
        [
            .. loanList.Loans
                .Where(loan => FineEstimateRules.IsLate(loan.DueAt, now))
                .OrderBy(loan => loan.DueAt)
                .ThenBy(loan => loan.ItemId.Value),
        ];

        List<LateBookResponse> lateBooks = [];
        if (late.Count > 0)
        {
            var (estimates, error) = await estimator.EstimateAsync(
                patron!.PatronTypeId!,
                [.. late.Select(loan => new LateLoan(loan.DueAt, loan.Price))],
                now,
                cancellationToken);
            if (error is not null)
            {
                return Failure(error);
            }

            lateBooks =
            [
                .. late.Zip(estimates!, (loan, estimate) => new LateBookResponse(
                    loan.ItemId.ToString(),
                    loan.BibliographicRecordId?.ToString(CultureInfo.InvariantCulture),
                    loan.Title,
                    loan.Barcode,
                    estimate.DueDate,
                    estimate.DaysLate,
                    estimate.EstimatedFine)),
            ];
        }

        return ApplicationResult<PatronFinesResponse>.Success(new PatronFinesResponse(
            FinesRules.Round(account.Value.Owed),
            FinesRules.Round(account.Value.UnappliedCredit),
            lateBooks,
            FinesRules.Round(lateBooks.Sum(book => book.EstimatedFine)),
            FinesRules.Round(FinesRules.DeferredOwed(patron!, account.Value))));
    }

    private static ApplicationResult<PatronFinesResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<PatronFinesResponse>(definition, FineOperationNames.Get, patronId);
}
