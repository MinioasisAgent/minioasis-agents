namespace Minioasis.Application.Deposits.Requests;

/// <summary>
/// The input to finish a deposit movement that stopped half-way: the patron's Koha number as the client sent it, not
/// yet validated (brief 060, part 3).
/// </summary>
public sealed record FinishDepositRequest(string? PatronId);
