using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Finds the title of a copy in the library system by the copy's barcode.
/// </summary>
public interface IFindTitleByBarcodeGateway
{
    /// <summary>
    /// Returns the title of the copy whose whole barcode is this one, compared without regard to letter case, or
    /// <c>null</c> when no copy has it (brief 059, rule 2). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<TitleOfCopy?> FindTitleByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken);
}
