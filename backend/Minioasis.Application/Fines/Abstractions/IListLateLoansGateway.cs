using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Fines.Abstractions;

/// <summary>
/// Reads the current loans of several patrons that were due before a moment, in one read of the library system, for the
/// fine so far of the late books of the patrons of one page of the Patrons list (brief 036, part 3).
/// </summary>
public interface IListLateLoansGateway
{
    /// <summary>
    /// Returns every current loan of the patrons in <paramref name="patronIds"/> whose due date-time is before
    /// <paramref name="dueBefore"/>, in any order, or the outcome that prevented it. <paramref name="patronIds"/> holds
    /// at least one patron. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<FinesGatewayResult<IReadOnlyList<PatronLateLoan>>> ListLateLoansAsync(
        IReadOnlyCollection<PatronId> patronIds,
        DateTimeOffset dueBefore,
        CancellationToken cancellationToken);
}
