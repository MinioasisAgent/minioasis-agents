namespace Minioasis.Application.Renewals.Requests;

/// <summary>
/// The input to renew a loan from the row of a loan: the patron id and the item id from the route, as the client sent
/// them, not yet validated (brief 021, part 3).
/// </summary>
public sealed record RenewLoanRequest(string PatronId, string ItemId);
