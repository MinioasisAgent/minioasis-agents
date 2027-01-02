namespace Minioasis.Application.Money.Responses;

/// <summary>
/// The totals of a period, the schema <c>MoneyTotals</c> of <c>contracts/minioasis.openapi.json</c> (brief 061, rules 8
/// and 9). A reversal lowers the total of what it reverses, so each can be below 0.
/// </summary>
public sealed record MoneyTotalsResponse(
    decimal Received,
    decimal HandedBack,
    decimal Cash,
    decimal Donated,
    decimal Kept,
    decimal Waived,
    decimal DepositsHeld);
