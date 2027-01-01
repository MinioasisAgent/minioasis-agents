namespace Minioasis.Application.TelegramLinks.Requests;

/// <summary>
/// The input to search the Telegram links, as the client sent it, not yet validated (brief 062, part 3). A value is
/// <c>null</c> when it is missing or null.
/// </summary>
public sealed record SearchTelegramLinksRequest(string? Text, int? Page, int? PageSize);
