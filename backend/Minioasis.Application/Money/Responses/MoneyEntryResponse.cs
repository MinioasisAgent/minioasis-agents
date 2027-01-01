namespace Minioasis.Application.Money.Responses;

/// <summary>
/// One money entry, the schema <c>MoneyEntry</c> of <c>contracts/minioasis.openapi.json</c> (brief 061, part 3).
/// <paramref name="Cash"/> and <paramref name="Deposit"/> say how the entry changes the cash and the deposit held, with
/// their sign.
/// </summary>
public sealed record MoneyEntryResponse(
    DateTimeOffset At,
    string Kind,
    decimal Amount,
    decimal Cash,
    decimal Deposit,
    MoneyPatronResponse Patron);
