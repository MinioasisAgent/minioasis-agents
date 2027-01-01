namespace Minioasis.Application.Deposits.Requests;

/// <summary>
/// The input to collect or hand back the deposit difference, as the client sent it and not yet validated: the patron's
/// Koha number from the route, and the body's difference, which is <c>null</c> when it is missing or null (brief 060,
/// part 3).
/// </summary>
public sealed record SettleDepositRequest(string? PatronId, decimal? Difference);
