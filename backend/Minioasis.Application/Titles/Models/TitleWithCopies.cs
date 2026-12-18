namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A title and every copy of it, as the library system holds them (brief 013, rule 10).
/// </summary>
/// <param name="Title">The title's fields.</param>
/// <param name="LastModified">
/// The library system's time of the title's last change, at the offset from UTC that it gave, or <c>null</c> when it
/// holds none (brief 027, rule 4).
/// </param>
/// <param name="Copies">Every copy of the title, in the order that the library system returned them.</param>
/// <param name="DateAdded">The day the library system added the title, or <c>null</c> when it holds none (brief 034, decision 4).</param>
public sealed record TitleWithCopies(
    StoredTitle Title,
    DateTimeOffset? LastModified,
    IReadOnlyList<CopyWithCirculation> Copies,
    DateOnly? DateAdded = null);
