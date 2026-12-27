using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Stores the mark of brief 030 on a patron: the termination (rule 6). The write is sent one time and is never repeated
/// (EX-010), and a write that fails is logged. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
/// cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPatronMarkGateway
{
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
