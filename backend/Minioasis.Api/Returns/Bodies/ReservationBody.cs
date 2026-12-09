using Minioasis.Application.Returns.Responses;

namespace Minioasis.Api.Returns.Bodies;

/// <summary>
/// The schema <c>Reservation</c> of <c>contracts/minioasis.openapi.json</c> (brief 008, part 3, rule 4). The trace
/// identifier is the request's, and is set only when Koha did not set the book aside.
/// </summary>
internal sealed record ReservationBody(bool SetAside, string? ErrorCode, string? TraceId, ReturnPersonResponse? Reader)
{
    public static ReservationBody From(ReservationResponse response, string traceId)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new ReservationBody(response.SetAside, response.ErrorCode, response.SetAside ? null : traceId, response.Reader);
    }
}
