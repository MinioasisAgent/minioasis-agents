namespace Minioasis.Application.Returns.Models;

/// <summary>
/// One returned loan in the list of recent returns, with the date-times at the library system's own offset from UTC
/// (brief 008, part 3, rules 6 and 7).
/// </summary>
/// <param name="BibliographicRecordId">The number of the book's title, or <c>null</c> when the book or its title is gone.</param>
/// <param name="Barcode">The book's barcode, or <c>null</c> when the book is gone.</param>
/// <param name="Title">The title, or <c>null</c> when the book is gone or its record has none.</param>
/// <param name="Member">The member who had borrowed the book, or <c>null</c> when the member is gone.</param>
public sealed record ReturnedLoan(
    int? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueAt,
    ReturnPatron? Member);
