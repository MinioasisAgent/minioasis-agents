namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// The copy that <c>addCopy</c> created: its number, as a decimal string, its barcode, its shelf mark, and its source.
/// It holds no status and no checkouts, because the library system computes the status only when it lists a title's
/// copies (brief 027); the schema <c>Copy</c> leaves those properties out of this answer.
/// </summary>
public sealed record CopyCreatedResponse(string Id, string? Barcode, string? ShelfMark, string? Source);
