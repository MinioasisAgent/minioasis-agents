using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// The fields of a Koha item, with its embedded bibliographic record, that a loan shows (brief 007, part 3), the
/// item's price (brief 031, rule 1), and whether it is on loan and damaged (brief 044, part 3).
/// </summary>
internal sealed record KohaLoanItem(
    ItemId ItemId,
    int? BibliographicRecordId,
    string? Barcode,
    string? Title,
    decimal? Price,
    bool OnLoan,
    bool Damaged)
{
    /// <summary>The fields of the item that a new loan shows.</summary>
    public LoanCopy Copy => new(ItemId, BibliographicRecordId, Barcode, Title, Price);
}
