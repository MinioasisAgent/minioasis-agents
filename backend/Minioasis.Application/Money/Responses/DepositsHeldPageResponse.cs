namespace Minioasis.Application.Money.Responses;

/// <summary>
/// The number of the patrons whose deposit held is not 0, and one page of them, the largest deposit first (brief 061,
/// part 3).
/// </summary>
public sealed record DepositsHeldPageResponse(int Total, IReadOnlyList<DepositHeldResponse> Deposits);
