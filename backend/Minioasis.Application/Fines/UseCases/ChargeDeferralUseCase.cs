using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Defers a charge, or undoes its deferral (brief 030, rule 5, and decision 5). The charge is read through the patron,
/// so that a charge of another patron is not found, as for a waiver (brief 022, rule 5). A deferral adds one attribute
/// <c>DEFERRED</c> with the charge number; undoing it deletes every such attribute, and stops at the first deletion
/// that fails. Nothing changes what the patron owes.
/// </summary>
internal sealed class ChargeDeferralUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    IPatronMarkGateway marks) : IDeferChargeUseCase, IUndeferChargeUseCase
{
    public async Task<ApplicationResult<FinesRecordedResponse>> DeferAsync(
        ChargeDeferralRequest request,
        CancellationToken cancellationToken)
    {
        const string operation = FineOperationNames.Defer;
        var (target, error) = await ReadAsync(request, operation, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var (patronId, chargeId, patron, charge) = target!;
        if (FinesRules.Round(charge.Owed) <= 0m)
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.AlreadySettled, operation);
        }

        if (FinesRules.IsDeferred(patron, charge.Id, charge.Owed))
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.AlreadyDeferred, operation);
        }

        return Answer(await marks.AddDeferralAsync(patronId, chargeId, cancellationToken), patronId, operation);
    }

    /// <summary>
    /// The contract answers only <c>fines.not_deferred</c> when nothing can be undone. A settled charge is never deferred
    /// (rule 5), so its leftover attributes are left alone.
    /// </summary>
    public async Task<ApplicationResult<FinesRecordedResponse>> UndeferAsync(
        ChargeDeferralRequest request,
        CancellationToken cancellationToken)
    {
        const string operation = FineOperationNames.Undefer;
        var (target, error) = await ReadAsync(request, operation, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var (patronId, _, patron, charge) = target!;
        if (!FinesRules.IsDeferred(patron, charge.Id, charge.Owed))
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.NotDeferred, operation);
        }

        foreach (var deferral in (patron.Deferrals ?? []).Where(deferral => deferral.ChargeId == charge.Id))
        {
            var removed = await marks.RemoveDeferralAsync(patronId, deferral, cancellationToken);
            if (removed != PatronMarkOutcome.Done)
            {
                return Answer(removed, patronId, operation);
            }
        }

        return Answer(PatronMarkOutcome.Done, patronId, operation);
    }

    /// <summary>The checks without a call to Koha (400), then the patron and the charge (404).</summary>
    private async Task<(Target? Target, ApplicationResult<FinesRecordedResponse>? Error)> ReadAsync(
        ChargeDeferralRequest request,
        string operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return (null, FinesFailure.Of<FinesRecordedResponse>(PatronErrorDefinitions.InvalidIdentifier, operation));
        }

        if (!ChargeId.TryCreate(request.ChargeId, out var chargeId))
        {
            return (null, FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.InvalidIdentifier, operation));
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return (null, FinesFailure.Of<FinesRecordedResponse>(patronError, operation, patronId));
        }

        var charge = await accounts.ReadChargeAsync(patronId, chargeId, cancellationToken);
        if (!charge.IsRead)
        {
            return (null, FinesFailure.Of<FinesRecordedResponse>(
                charge.Outcome == FinesGatewayOutcome.ChargeNotFound
                    ? FineErrorDefinitions.ChargeNotFound
                    : FinesRules.ErrorOf(charge.Outcome),
                operation));
        }

        return (new Target(patronId, chargeId, patron!, charge.Value), null);
    }

    private static ApplicationResult<FinesRecordedResponse> Answer(PatronMarkOutcome outcome, PatronId patronId, string operation) =>
        outcome == PatronMarkOutcome.Done
            ? ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()))
            : FinesFailure.Of<FinesRecordedResponse>(PatronMarkRules.ErrorOf(outcome), operation);

    private sealed record Target(PatronId PatronId, ChargeId ChargeId, GetPatronResponse Patron, AccountCharge Charge);
}
