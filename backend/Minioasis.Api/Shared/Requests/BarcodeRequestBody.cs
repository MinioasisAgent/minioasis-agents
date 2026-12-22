namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// The body <c>{"barcode": "…"}</c> of renewing a loan by barcode (brief 021). Checking out a book shared it until
/// brief 045 gave its body a second field (<see cref="Loans.Requests.CheckOutBookRequestBody"/>). Application removes
/// the white space and checks the length (CD-002).
/// </summary>
internal sealed record BarcodeRequestBody(string? Barcode);
