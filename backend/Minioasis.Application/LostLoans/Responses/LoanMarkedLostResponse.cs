namespace Minioasis.Application.LostLoans.Responses;

/// <summary>
/// The loan of the copy <paramref name="ItemId"/> was marked lost. The route answers without a body (brief 039, part 3).
/// </summary>
public sealed record LoanMarkedLostResponse(string ItemId);
