using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Reads the charge whose deferral is added or undone (brief 030, rule 5, and decision 5). The charge is read through
/// the patron, so that a charge of another patron is not found, as for a waiver (brief 022, rule 5).
/// </summary>
public sealed class DeferralChargeReader(FinesPatronReader patrons, IPatronAccountGateway accounts)
{
    /// <summary>The checks without a call to Koha (400), then the patron and the charge (404).</summary>
    internal async Task<(Target? Target, ApplicationResult<FinesRecordedResponse>? Error)> ReadAsync(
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

    /// <summary>The answer to a change of the charge's deferral attributes: the patron's number, or the Koha error.</summary>
    internal static ApplicationResult<FinesRecordedResponse> Answer(PatronMarkOutcome outcome, PatronId patronId, string operation) =>
        outcome == PatronMarkOutcome.Done
            ? ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()))
            : FinesFailure.Of<FinesRecordedResponse>(PatronMarkRules.ErrorOf(outcome), operation);

    /// <summary>The patron and the charge that were read.</summary>
    internal sealed record Target(PatronId PatronId, ChargeId ChargeId, GetPatronResponse Patron, AccountCharge Charge);
}
