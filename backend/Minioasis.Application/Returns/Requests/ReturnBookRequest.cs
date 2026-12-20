namespace Minioasis.Application.Returns.Requests;

/// <summary>
/// The input to return a book: the barcode from the body, as the client sent it, not yet validated (brief 008,
/// part 3). The barcode is <c>null</c> when it is missing or null. <paramref name="Damaged"/> is whether staff ticked
/// "Damaged", and is false when the body does not hold it (brief 044, part 3).
/// </summary>
public sealed record ReturnBookRequest(string? Barcode, bool Damaged = false);
