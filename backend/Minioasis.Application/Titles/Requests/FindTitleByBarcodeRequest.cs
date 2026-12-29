namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to find the title of a copy, the schema <c>BarcodeOfCopy</c>: the barcode as the client sent it, not yet
/// validated (brief 059, part 3). It is <c>null</c> when it is missing or null.
/// </summary>
public sealed record FindTitleByBarcodeRequest(string? Barcode);
