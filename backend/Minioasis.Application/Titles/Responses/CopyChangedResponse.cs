namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// The copy <paramref name="Id"/> was saved or removed. The route answers without a body (brief 014, part 3).
/// </summary>
public sealed record CopyChangedResponse(string Id);
