namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to list a title's reservations: the title id, not yet validated (brief 038, part 3, "Koha operations").
/// </summary>
public sealed record ListTitleReservationsRequest(string TitleId);
