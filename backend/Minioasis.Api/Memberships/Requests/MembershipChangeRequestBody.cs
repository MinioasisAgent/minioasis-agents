namespace Minioasis.Api.Memberships.Requests;

/// <summary>
/// The body of <c>upgradeMembership</c> and <c>renewMembership</c>, the contract's <c>MembershipChange</c> (brief 029,
/// part 3; brief 060, part 3). Application checks the values (CD-002).
/// </summary>
internal sealed record MembershipChangeRequestBody(string? PatronTypeId, decimal? Amount, decimal? DepositDifference, string? ExpiryDate);
