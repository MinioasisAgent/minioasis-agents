namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// The reservation <paramref name="Id"/> was cancelled. The route answers without a body (brief 023, part 3).
/// </summary>
public sealed record ReservationCancelledResponse(string Id);
