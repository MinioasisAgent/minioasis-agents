namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// The body <c>{"barcode": "…"}</c> that checking out a book (brief 007) and renewing a loan by barcode (brief 021)
/// share. Application removes the white space and checks the length (CD-002).
/// </summary>
internal sealed record BarcodeRequestBody(string? Barcode);
