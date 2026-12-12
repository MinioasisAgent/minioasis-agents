namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One copy of a title: its number, as a decimal string, its barcode, its shelf mark, and its source (brief 026).
/// </summary>
public sealed record CopyResponse(string Id, string? Barcode, string? ShelfMark, string? Source);
