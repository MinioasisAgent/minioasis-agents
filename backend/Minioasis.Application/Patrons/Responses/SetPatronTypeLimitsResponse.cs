namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The limits of the patron type with the code <paramref name="Id"/> were set. The route answers without a body
/// (brief 004, part 3).
/// </summary>
public sealed record SetPatronTypeLimitsResponse(string Id);
