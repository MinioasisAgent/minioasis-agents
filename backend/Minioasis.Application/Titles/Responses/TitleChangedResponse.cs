namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// The title <paramref name="Id"/> was saved or removed. The route answers without a body (brief 014, part 3).
/// </summary>
public sealed record TitleChangedResponse(string Id);
