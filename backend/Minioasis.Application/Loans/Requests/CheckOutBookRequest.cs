namespace Minioasis.Application.Loans.Requests;

/// <summary>
/// The input to check out a book: the patron id from the route and the barcode from the body, as the client sent them,
/// not yet validated (brief 007, part 3). The barcode is <c>null</c> when it is missing or null.
/// <paramref name="CheckOutAnyway"/> is whether a reservation for another patron is overridden (brief 045, part 3); a
/// missing value is <c>false</c>.
/// </summary>
public sealed record CheckOutBookRequest(string PatronId, string? Barcode, bool CheckOutAnyway = false);
