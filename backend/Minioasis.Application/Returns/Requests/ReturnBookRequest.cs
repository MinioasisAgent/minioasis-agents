namespace Minioasis.Application.Returns.Requests;

/// <summary>
/// The input to return a book: the barcode from the body, as the client sent it, not yet validated (brief 008,
/// part 3). The barcode is <c>null</c> when the body could not be read as a JSON object whose <c>barcode</c> is a
/// string.
/// </summary>
public sealed record ReturnBookRequest(string? Barcode);
