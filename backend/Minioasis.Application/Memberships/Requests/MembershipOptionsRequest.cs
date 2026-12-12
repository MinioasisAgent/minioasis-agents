namespace Minioasis.Application.Memberships.Requests;

/// <summary>
/// The input to list the upgrades or the renewal choices: the patron's Koha number as the client sent it, not yet
/// validated.
/// </summary>
public sealed record MembershipOptionsRequest(string? PatronId);
