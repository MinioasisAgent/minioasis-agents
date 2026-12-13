using Minioasis.Application.Items.Models;

namespace Minioasis.Application.Loans.Models;

/// <summary>
/// One loan that the library system holds as current: the loan's own number, the item, its title, the checkout and due
/// date-times with the library system's own offset from UTC, not converted (brief 007, part 3, rule 7), and how often
/// the loan has been renewed (brief 021, rule 9).
/// </summary>
/// <param name="BibliographicRecordId">The number of the item's title, or <c>null</c> when the title is gone.</param>
/// <param name="Barcode">The item's barcode, or <c>null</c> when it has none.</param>
/// <param name="Title">The title, or <c>null</c> when it has none.</param>
/// <param name="Renewals">How many times the loan has been renewed: 0 or more.</param>
/// <param name="Price">The price of the item, above 0, or <c>null</c> when it has none (brief 031, rule 1).</param>
public sealed record CurrentLoan(
    LoanId LoanId,
    ItemId ItemId,
    int? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset CheckedOutAt,
    DateTimeOffset DueAt,
    int Renewals,
    decimal? Price);
