namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// The patron for whom a book is set aside (brief 023, part 2, step 7): the schema <c>ReadyPatron</c>.
/// </summary>
/// <param name="Name">The first name, a space, and the last name; a part that the library system does not hold is left out.</param>
public sealed record ReadyPatronResponse(string Id, string? CardNumber, string Name, string? Mobile);
