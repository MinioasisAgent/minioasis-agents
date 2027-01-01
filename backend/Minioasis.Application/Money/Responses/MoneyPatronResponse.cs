namespace Minioasis.Application.Money.Responses;

/// <summary>
/// The patron of a money entry or of a deposit, the schema <c>MoneyPatron</c> of
/// <c>contracts/minioasis.openapi.json</c>. The card number and the name are <c>null</c> for a deleted patron.
/// </summary>
public sealed record MoneyPatronResponse(string Id, string? CardNumber, string? Name);
