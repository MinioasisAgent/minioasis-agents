namespace Minioasis.Application.Memberships.Requests;

/// <summary>
/// The input to an upgrade or a renewal, as the client sent it and not yet validated: the patron's Koha number from the
/// route, and the body's patron type, amount, deposit difference, and expiration date, each <c>null</c> when it is
/// missing or null.
/// </summary>
public sealed record ChangeMembershipRequest(string? PatronId, string? PatronTypeId, decimal? Amount, decimal? DepositDifference, string? ExpiryDate);
