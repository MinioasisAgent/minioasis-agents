using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// The patron for whom a book is set aside, with what staff need to contact the patron (brief 023, part 2, step 7). A
/// part that the library system does not hold, or holds empty, is <c>null</c>.
/// </summary>
public sealed record ReadyPatron(PatronId Id, string? CardNumber, string? FirstName, string? LastName, string? Mobile);
