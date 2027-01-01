namespace Minioasis.Application.TelegramLinks.Responses;

/// <summary>
/// One page of the Telegram links, the newest registration first, and the number of all links that match (brief 062,
/// part 3). The page is empty when it lies past the end.
/// </summary>
public sealed record TelegramLinkPageResponse(int Total, IReadOnlyList<TelegramLinkResponse> Links);
