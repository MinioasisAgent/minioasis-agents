namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The patron that the library system created, with the names as it stored them.
/// </summary>
public sealed record AddedPatron(PatronId Id, string CardNumber, string FirstName, string LastName);
