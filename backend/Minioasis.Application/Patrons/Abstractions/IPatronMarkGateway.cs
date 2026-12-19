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

    /// <summary>Marks the patron as terminated on <paramref name="on"/> for <paramref name="reason"/>.</summary>
    Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        CancellationToken cancellationToken);
}
