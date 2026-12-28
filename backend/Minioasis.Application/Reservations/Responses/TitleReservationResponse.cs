namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// One current reservation of a title, of any patron, with its state and its place as a patron's own list gives them
/// (brief 023, part 3, rule 8), and whether it is suspended (brief 038, rule 7).
/// </summary>
public sealed record TitleReservationResponse(
    string Id,
    string PatronId,
    string State,
    int? QueuePosition,
    DateOnly? LastDay,
    bool Suspended);
