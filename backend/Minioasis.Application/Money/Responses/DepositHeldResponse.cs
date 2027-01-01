namespace Minioasis.Application.Money.Responses;

/// <summary>
/// The deposit held for one patron, the schema <c>DepositHeld</c> of <c>contracts/minioasis.openapi.json</c>.
/// <paramref name="Owes"/> is what the patron owes today, or <c>null</c> for a deleted patron.
/// </summary>
public sealed record DepositHeldResponse(MoneyPatronResponse Patron, decimal Held, decimal? Owes);
