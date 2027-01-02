namespace Minioasis.Application.Money.Responses;

/// <summary>
/// The totals of a period, the number of its entries, and one page of them, newest first (brief 061, part 3).
/// </summary>
public sealed record MoneyPageResponse(MoneyTotalsResponse Totals, int Total, IReadOnlyList<MoneyEntryResponse> Entries);
