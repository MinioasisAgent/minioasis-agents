namespace Minioasis.Application.Members.Requests;

/// <summary>
/// The input to edit a member (brief 009, part 3): the member's Koha number from the address, and the fields of the
/// body, which are those of an add request. Neither is validated yet.
/// </summary>
public sealed record UpdateMemberRequest(string? Id, AddMemberRequest Fields);
