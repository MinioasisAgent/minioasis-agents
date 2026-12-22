using Minioasis.Application.Items.Models;

namespace Minioasis.Application.Loans.Models;

/// <summary>
/// A copy that the library system found by its barcode, with the fields that its new loan shows (brief 007, part 3):
/// the item, its title, and its price (brief 031, rule 1).
/// </summary>
/// <param name="BibliographicRecordId">The number of the item's title, or <c>null</c> when the title is gone.</param>
/// <param name="Barcode">The item's barcode, or <c>null</c> when it has none.</param>
/// <param name="Title">The title, or <c>null</c> when it has none.</param>
/// <param name="Price">The price of the item, above 0, or <c>null</c> when it has none.</param>
public sealed record LoanCopy(
    ItemId ItemId,
    int? BibliographicRecordId,
    string? Barcode,
    string? Title,
    decimal? Price);
