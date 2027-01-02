namespace Minioasis.Application.Money.Requests;

/// <summary>
/// The input to search the money entries of a period, as the client sent it, not yet validated (brief 061, part 3). A
/// value is <c>null</c> when it is missing or null.
/// </summary>
public sealed record SearchMoneyRequest(string? From, string? To, int? Page, int? PageSize);
