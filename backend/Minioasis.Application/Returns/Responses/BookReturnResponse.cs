namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// The return that <c>returnBook</c> recorded (brief 008, part 3). The date-times keep Koha's offset (rule 7).
/// </summary>
public sealed record BookReturnResponse(
    string BibliographicRecordId,
    string Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueDate,
    ReturnPersonResponse? Patron,
    ReservationResponse? Reservation);
