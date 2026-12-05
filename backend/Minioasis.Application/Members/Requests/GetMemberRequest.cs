namespace Minioasis.Application.Members.Requests;

/// <summary>
/// The input to get member: the member's Koha number as the client sent it, not yet validated.
/// </summary>
public sealed record GetMemberRequest(string? Id);
