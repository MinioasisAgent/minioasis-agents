namespace Minioasis.Application.Covers.Responses;

/// <summary>
/// The cover photo of the title <paramref name="Id"/> was stored or deleted. The route answers without a body
/// (brief 012, part 3).
/// </summary>
public sealed record TitleCoverChangedResponse(string Id);
