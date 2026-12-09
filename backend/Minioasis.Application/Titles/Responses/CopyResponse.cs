namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One copy of a title: its number, as a decimal string, its barcode, and its shelf mark.
/// </summary>
public sealed record CopyResponse(string Id, string? Barcode, string? ShelfMark);
