using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Corrects a payment, or a part of it, or a whole waiver with one opposite charge, which the patron then owes; the
/// wrong entry stays (brief 061, rules 1 to 3). The earlier corrections are read immediately before the write, and the
/// correction is sent only when Koha gives the correctable amount that staff saw. So a repeated press after a lost
/// answer writes nothing (part 5). The patron is not told (rule 6).
/// </summary>
public sealed class CorrectCreditUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits) : IUseCase<CorrectCreditRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        CorrectCreditRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        // Koha numbers charges and credits in one series, so the rule of a charge's number is that of a credit's.
        if (!ChargeId.TryCreate(request.CreditId, out var creditId))
        {
            return Failure(FineErrorDefinitions.InvalidIdentifier);
        }

        if (FinesRules.TypedReason(request.Reason) is not { } reason
            || request.Amount is not (> 0m and var amount)
            || FinesRules.Round(amount) != amount
            || request.Correctable is not { } shownCorrectable
            || amount > shownCorrectable)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        if (await accounts.ReadCreditAsync(patronId, creditId, cancellationToken) is not { } credit)
        {
            return Failure(FineErrorDefinitions.CreditNotFound);
        }

        if (credit.CreditType == CreditTypes.Waiver && amount != shownCorrectable)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.IsUnfinished(patron!.Termination is not null))
        {
            return Failure(DepositErrorDefinitions.Unfinished);
        }

        string? debitType = credit.CreditType switch
        {
            CreditTypes.Payment => DebitTypes.PaymentReversed,
            CreditTypes.Waiver => DebitTypes.WaiverReversed,
            _ => null,
        };
        if (debitType is null)
        {
            return Failure(FineErrorDefinitions.NotCorrectable);
        }

        var correctable = CorrectionRules.Correctable(credit, deposit);
        if (shownCorrectable != correctable)
        {
            return Failure(FineErrorDefinitions.CorrectionChanged, amount: FinesRules.Format(correctable));
        }

        await accounts.AddChargeAsync(patronId, debitType, amount, CorrectionNote.For(credit.Id, reason), cancellationToken);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
