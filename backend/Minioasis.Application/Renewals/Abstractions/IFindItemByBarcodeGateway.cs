using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Renewals.Abstractions;

/// <summary>
/// Finds an item in the library system by its barcode.
/// </summary>
public interface IFindItemByBarcodeGateway
{
    /// <summary>
    /// Returns the number of the item whose barcode is exactly this one, as brief 007, rule 3, matches it, or
    /// <c>null</c> when no item has it (brief 021, rule 3). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ItemId?> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken);
}
