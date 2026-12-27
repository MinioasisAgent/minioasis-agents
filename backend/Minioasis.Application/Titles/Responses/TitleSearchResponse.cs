namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One page of the result of a title search, the schema <c>TitleSearchResult</c> (brief 010, part 3). It holds no
/// total, because the library system's list of titles gives none; <see cref="UseCases.CountTitlesUseCase"/> counts the
/// titles in a request of its own (brief 010, decision 1).
/// </summary>
/// <param name="HasMore">Whether at least one more title follows this page.</param>
/// <param name="Titles">The titles of the page, empty when nothing matches or the page lies past the end.</param>
public sealed record TitleSearchResponse(bool HasMore, IReadOnlyList<TitleListEntryResponse> Titles);
