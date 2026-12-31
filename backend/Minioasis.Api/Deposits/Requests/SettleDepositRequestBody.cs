namespace Minioasis.Api.Deposits.Requests;

/// <summary>
/// The body of <c>settleDeposit</c>, the contract's <c>DepositSettlement</c> (brief 060, part 3). Application checks
/// that the difference is given with at most two decimal places (CD-002).
/// </summary>
internal sealed record SettleDepositRequestBody(decimal? Difference);
