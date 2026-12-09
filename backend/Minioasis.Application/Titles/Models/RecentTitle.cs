namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One title in the list of the titles added last, as the library system describes it.
/// </summary>
public sealed record RecentTitle(TitleId Id, string? Title, string? Author, string? Isbn);
