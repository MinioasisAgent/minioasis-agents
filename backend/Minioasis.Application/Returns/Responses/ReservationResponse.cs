namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// The reservation of a returned book (brief 008, part 3, rule 4). When the book was not set aside,
/// <see cref="ErrorCode"/> is <c>returns.reservation_not_set_aside</c>, and <see cref="Cause"/> holds Koha's message
/// and error code for the log; the cause is never sent to the client.
/// </summary>
public sealed record ReservationResponse(bool SetAside, string? ErrorCode, ReturnPersonResponse? Reader, string? Cause);
