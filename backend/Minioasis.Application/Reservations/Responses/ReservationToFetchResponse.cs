using Minioasis.Application.Returns.Responses;

namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A reserved title with at least one copy on the shelf (brief 023, part 2, step 11; rule 10): the schema
/// <c>ReservationToFetch</c>.
/// </summary>
/// <param name="Barcodes">The barcodes of the title's copies on the shelf.</param>
/// <param name="Patron">The patron first in the title's queue, or <c>null</c> when the library system no longer holds the patron.</param>
/// <param name="ReservedOn">The day on which that patron's reservation was placed.</param>
public sealed record ReservationToFetchResponse(
    string TitleId,
    string? Title,
    IReadOnlyList<string> Barcodes,
    ReturnPersonResponse? Patron,
    DateOnly ReservedOn);
