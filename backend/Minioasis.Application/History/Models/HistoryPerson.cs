namespace Minioasis.Application.History.Models;

/// <summary>
/// A patron that the library system holds: the number, and the card number, the first name, and the last name, each
/// <c>null</c> when it holds none.
/// </summary>
public sealed record HistoryPerson(int Number, string? CardNumber, string? FirstName, string? LastName);
