using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Checks out a book in the library system.
/// </summary>
public interface ICheckOutBookGateway
{
    /// <summary>
    /// Finds the item with exactly this barcode, asks the library system whether the patron may borrow it, and only
    /// then checks it out, without any confirmation or override (brief 007, part 3, rules 3 to 6). Returns the new
    /// loan, or the outcome that prevented it. The patron must exist. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<CheckOutBookGatewayResult> CheckOutBookAsync(PatronId patronId, Barcode barcode, CancellationToken cancellationToken);
}
