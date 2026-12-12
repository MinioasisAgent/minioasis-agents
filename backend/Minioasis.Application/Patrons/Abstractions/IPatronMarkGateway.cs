using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Stores and deletes the marks of brief 030 on a patron: the deferral of a charge (rule 5) and the termination (rule
/// 6). Each write is sent one time and is never repeated (EX-010), and a write that fails is logged. Cancellation by
/// the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPatronMarkGateway
{
    /// <summary>Marks the charge <paramref name="chargeId"/> as deferred.</summary>
    Task<PatronMarkOutcome> AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken);

    /// <summary>Deletes one stored deferral. A deferral that is already gone counts as deleted.</summary>
    Task<PatronMarkOutcome> RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken);

    /// <summary>Marks the patron as terminated on <paramref name="on"/> for <paramref name="reason"/>.</summary>
    Task<PatronMarkOutcome> AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        CancellationToken cancellationToken);
}
