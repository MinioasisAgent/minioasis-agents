using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Results;

namespace Minioasis.Application.Renewals.Abstractions;

/// <summary>
/// Finds an item in the library system by its barcode.
/// </summary>
public interface IFindItemByBarcodeGateway
{
    /// <summary>
    /// Returns the number of the item whose barcode is exactly this one, as brief 007, rule 3, matches it, or the outcome
    /// that prevented it (brief 021, rule 3). Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<FindItemByBarcodeGatewayResult> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken);
}
