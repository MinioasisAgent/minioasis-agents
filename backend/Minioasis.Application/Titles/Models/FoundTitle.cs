namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One title of a page of the titles list, as the library system describes it (brief 010, part 3).
/// </summary>
/// <param name="Id">The title's number.</param>
/// <param name="Title">The title, or <c>null</c> when the library system holds none.</param>
/// <param name="Author">The author, or <c>null</c>.</param>
/// <param name="Isbn">The ISBN, or <c>null</c>.</param>
/// <param name="MaterialTypeCode">The code of the title's material type, or <c>null</c> when the title has none.</param>
/// <param name="CopyCount">The number of the title's copies.</param>
/// <param name="DateAdded">The date on which the library system created the title, or <c>null</c>.</param>
public sealed record FoundTitle(
    TitleId Id,
    string? Title,
    string? Author,
    string? Isbn,
    string? MaterialTypeCode,
    int CopyCount,
    DateOnly? DateAdded);
