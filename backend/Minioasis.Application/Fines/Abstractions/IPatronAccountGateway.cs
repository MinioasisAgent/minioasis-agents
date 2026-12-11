using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Fines.Abstractions;

/// <summary>
/// Reads a patron's account from the library system, and records a payment or a waiver in it (brief 022, part 3).
/// Each write is sent one time and is never repeated (EX-010). Cancellation by the caller is thrown as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPatronAccountGateway
{
    /// <summary>Returns the totals of the patron's account.</summary>
    Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page of the patron's charges, the largest owed amount first, then the newest, then the highest
    /// account line number, in the library system's order, with the book that each names (rule 8).
    /// </summary>
    Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page of the patron's credits, the newest first, then the highest account line number, in the
    /// library system's order (rule 8).
    /// </summary>
    Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the patron's own charge, without its book, or <see cref="FinesGatewayOutcome.ChargeNotFound"/> when the
    /// patron has no charge with this number (rule 5).
    /// </summary>
    Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(
        PatronId patronId,
        ChargeId chargeId,
        CancellationToken cancellationToken);

    /// <summary>Records one payment of <paramref name="amount"/>, which the library system sets against every owed charge (rule 4).</summary>
    Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken);

    /// <summary>Records one waiver of <paramref name="amount"/>, set against the one charge <paramref name="chargeId"/> (rule 5).</summary>
    Task<FinesGatewayOutcome> WaiveAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken);
}
