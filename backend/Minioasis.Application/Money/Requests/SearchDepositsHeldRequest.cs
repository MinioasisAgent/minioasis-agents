namespace Minioasis.Application.Money.Requests;

/// <summary>
/// The input to search the deposits held at the end of a day, as the client sent it, not yet validated (brief 061, part
/// 3). A value is <c>null</c> when it is missing or null.
/// </summary>
public sealed record SearchDepositsHeldRequest(string? On, int? Page, int? PageSize);
