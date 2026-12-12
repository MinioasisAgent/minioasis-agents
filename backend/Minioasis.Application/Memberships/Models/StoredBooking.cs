namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// A patron type booked at a renewal, as the library system stores it (brief 029, rule 8, and decision 3).
/// </summary>
/// <param name="Id">The library system's number of the stored booking, which removing it needs.</param>
/// <param name="PatronTypeId">The code of the booked patron type.</param>
/// <param name="From">The day the booked type starts.</param>
public sealed record StoredBooking(int Id, string PatronTypeId, DateOnly From);
