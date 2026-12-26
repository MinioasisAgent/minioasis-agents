using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Stores and deletes the marks of brief 030 on a patron: the deferral of a charge (rule 5) and the termination (rule
/// 6). Each write is sent one time and is never repeated (EX-010), and a write that fails is logged. A failure of Koha
/// is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPatronMarkGateway
{
    /// <summary>Marks the charge <paramref name="chargeId"/> as deferred.</summary>
    Task AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken);

    /// <summary>Deletes one stored deferral. A deferral that is already gone counts as deleted.</summary>
    Task RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the patron as terminated on <paramref name="on"/> for <paramref name="reason"/>, with the amount
    /// <paramref name="donated"/> for <see cref="TerminationReason.DepositDonated"/> and the text
    /// <paramref name="explanation"/> for <see cref="TerminationReason.RulesBroken"/>, both already checked; each is
    /// <c>null</c> for the other reasons.
    /// </summary>
    Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        decimal? donated,
        string? explanation,
        CancellationToken cancellationToken);
}
