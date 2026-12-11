namespace Minioasis.Application.Renewals.Requests;

/// <summary>
/// The input to renew a loan by the book's barcode: the patron id from the route and the barcode from the body, as the
/// client sent them, not yet validated (brief 021, part 3). The barcode is <c>null</c> when the body could not be read
/// as a JSON object whose <c>barcode</c> is a string.
/// </summary>
public sealed record RenewLoanByBarcodeRequest(string PatronId, string? Barcode);
