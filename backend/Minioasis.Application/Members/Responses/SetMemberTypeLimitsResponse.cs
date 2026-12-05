namespace Minioasis.Application.Members.Responses;

/// <summary>
/// The limits of the member type with the code <paramref name="Id"/> were set. The route answers without a body
/// (brief 004, part 3).
/// </summary>
public sealed record SetMemberTypeLimitsResponse(string Id);
