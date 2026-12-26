namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to set a copy aside: the barcode from the body, as the client sent it, not yet validated (brief 023, part
/// 3, rule 11). The barcode is <c>null</c> when it is missing or null.
/// </summary>
public sealed record SetAsideCopyRequest(string? Barcode);
