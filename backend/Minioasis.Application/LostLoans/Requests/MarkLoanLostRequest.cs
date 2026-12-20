namespace Minioasis.Application.LostLoans.Requests;

/// <summary>
/// The input to mark a loan lost (brief 039, <c>markLoanLost</c>): the patron id and the item id, exactly as they
/// appeared in the route.
/// </summary>
public sealed record MarkLoanLostRequest(string PatronId, string ItemId);
