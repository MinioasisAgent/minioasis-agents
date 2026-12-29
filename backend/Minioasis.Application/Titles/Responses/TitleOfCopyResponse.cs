namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// The title of the copy that has a given barcode, the schema <c>TitleOfCopy</c> of
/// <c>contracts/minioasis.openapi.json</c> (brief 059, part 3): its number, as a decimal string, and its name, or
/// <c>null</c> when the library system holds none.
/// </summary>
public sealed record TitleOfCopyResponse(string Id, string? Title);
