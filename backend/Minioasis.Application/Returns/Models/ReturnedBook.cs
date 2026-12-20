namespace Minioasis.Application.Returns.Models;

/// <summary>
/// The return that the library system recorded for one book, with the date-times at the library system's own offset
/// from UTC, not converted (brief 008, part 3, rule 7).
/// </summary>
/// <param name="Title">The title, or <c>null</c> when the book's record has none.</param>
/// <param name="Patron">The patron who had borrowed the book, or <c>null</c> when the answer holds none (rule 5).</param>
/// <param name="Reservation">The reservation that the library system found, or <c>null</c> when it found none.</param>
/// <param name="Damaged">Whether the library system holds the returned copy as damaged (brief 044, rule 2).</param>
public sealed record ReturnedBook(
    int BibliographicRecordId,
    string Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueAt,
    ReturnPatron? Patron,
    FoundReservation? Reservation,
    bool Damaged);
