using Minioasis.Application.Items.Models;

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
    bool Damaged);
