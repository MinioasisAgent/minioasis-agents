namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One title of a page of the titles list, as the library system describes it (briefs 010 and 027, part 3).
/// </summary>
/// <param name="Id">The title's number.</param>
/// <param name="Title">The title, or <c>null</c> when the library system holds none.</param>
/// <param name="Author">The author, or <c>null</c>.</param>
/// <param name="Isbn">The ISBN, or <c>null</c>.</param>
/// <param name="MaterialTypeCode">The code of the title's material type, or <c>null</c> when the title has none.</param>
/// <param name="Copies">The checkouts of each of the title's copies; their number is the number of copies.</param>
/// <param name="LastModified">The library system's time of the title's last change, at its offset from UTC, or <c>null</c>.</param>
public sealed record FoundTitle(
    TitleId Id,
    string? Title,
    string? Author,
    string? Isbn,
    string? MaterialTypeCode,
    IReadOnlyList<CheckoutSummary> Copies,
    DateTimeOffset? LastModified);
