using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// The reads and the two writes of checking out a book despite a reservation for another patron (brief 045, part 3).
/// Each write is sent one time and is never repeated (rule 5; EX-010). A failure of Koha is thrown as
/// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICheckOutAnywayGateway
{
    /// <summary>Returns the copy whose barcode is exactly this one, as brief 007, rule 3, matches it, or <c>null</c> when no copy has it.</summary>
    Task<LoanCopy?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the library system whether the patron may borrow the copy (brief 007, rule 4), and tells a reservation for
    /// another patron apart from every other reason (brief 045, rule 2). The patron must exist.
    /// </summary>
    Task<CheckOutAvailabilityGatewayResult> CheckAvailabilityAsync(PatronId patronId, LoanCopy copy, CancellationToken cancellationToken);

    /// <summary>
    /// The first write: takes the copy away from the reservation, clears its setting aside, and makes it first in the
    /// queue (rule 3). Returns <c>false</c> when the reservation no longer exists (rule 5).
    /// </summary>
    Task<bool> PutReservationFirstInQueueAsync(ReservationId reservationId, CancellationToken cancellationToken);

    /// <summary>
    /// The second write: checks the copy out to the patron, with the confirmation when one is given (rules 2 and 4).
    /// Returns the new loan, or the refusal of brief 007, rule 6.
    /// </summary>
    Task<CheckOutBookGatewayResult> CheckOutAsync(
        PatronId patronId,
        LoanCopy copy,
        string? confirmationToken,
        CancellationToken cancellationToken);
}
