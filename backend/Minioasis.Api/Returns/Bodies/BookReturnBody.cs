using Minioasis.Application.Returns.Responses;

namespace Minioasis.Api.Returns.Bodies;

/// <summary>
/// The 200 of <c>returnBook</c>, the schema <c>BookReturn</c> of <c>contracts/minioasis.openapi.json</c>. It differs
/// from the use case's response only in the reservation, which carries the request's trace identifier in place of
/// Koha's cause.
/// </summary>
internal sealed record BookReturnBody(
    string BibliographicRecordId,
    string Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueDate,
    int DaysLate,
    bool Damaged,
    ReturnPersonResponse? Patron,
    ReservationBody? Reservation)
{
    public static BookReturnBody From(BookReturnResponse response, string traceId)
    {
        return new BookReturnBody(
            response.BibliographicRecordId,
            response.Barcode,
            response.Title,
            response.ReturnedAt,
            response.DueDate,
            response.DaysLate,
            response.Damaged,
            response.Patron,
            response.Reservation is null ? null : ReservationBody.From(response.Reservation, traceId));
    }
}
