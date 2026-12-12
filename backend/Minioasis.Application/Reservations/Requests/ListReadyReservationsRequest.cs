namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to list the books ready for pickup: the query parameters <c>page</c> and <c>pageSize</c> as the client
/// sent them, not yet validated (brief 023, part 3). Each is <c>null</c> when the client did not send it.
/// </summary>
public sealed record ListReadyReservationsRequest(string? Page, string? PageSize);
