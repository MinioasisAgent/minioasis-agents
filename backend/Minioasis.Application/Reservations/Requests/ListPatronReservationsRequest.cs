namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to list a patron's reservations: the patron id from the route, not yet validated (brief 023, part 3).
/// </summary>
public sealed record ListPatronReservationsRequest(string PatronId);
