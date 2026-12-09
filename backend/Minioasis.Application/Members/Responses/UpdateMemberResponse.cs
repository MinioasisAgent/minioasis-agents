namespace Minioasis.Application.Members.Responses;

/// <summary>
/// The member with the Koha number <paramref name="Id"/> was changed. The route answers without a body (brief 009,
/// part 3).
/// </summary>
public sealed record UpdateMemberResponse(string Id);
