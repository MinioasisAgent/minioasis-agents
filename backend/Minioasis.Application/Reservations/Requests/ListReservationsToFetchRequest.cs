namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to list the reserved titles with a copy on the shelf: the query parameters <c>page</c> and
/// <c>pageSize</c> as the client sent them, not yet validated (brief 023, part 3, rule 1). Each is <c>null</c> when the
/// client did not send it.
/// </summary>
public sealed record ListReservationsToFetchRequest(string? Page, string? PageSize);
