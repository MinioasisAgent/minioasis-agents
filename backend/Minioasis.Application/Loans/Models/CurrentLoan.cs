using Minioasis.Application.Items.Models;

namespace Minioasis.Application.Loans.Models;

/// <summary>
/// One loan that the library system holds as current: the item, its title, and the checkout and due date-times with
/// the library system's own offset from UTC, not converted (brief 007, part 3, rule 7).
/// </summary>
/// <param name="BibliographicRecordId">The number of the item's title, or <c>null</c> when the title is gone.</param>
/// <param name="Barcode">The item's barcode, or <c>null</c> when it has none.</param>
/// <param name="Title">The title, or <c>null</c> when it has none.</param>
public sealed record CurrentLoan(
    ItemId ItemId,
    int? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset CheckedOutAt,
    DateTimeOffset DueAt);
