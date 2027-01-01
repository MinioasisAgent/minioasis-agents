namespace Minioasis.Application.TelegramLinks.Responses;

/// <summary>
/// One Telegram chat and its patron, which is <c>null</c> when the library system holds no patron with the link's number
/// (brief 062, rule 5). <paramref name="RegisteredAt"/> has the offset of the library's time zone.
/// </summary>
public sealed record TelegramLinkResponse(
    string ChatId,
    TelegramLinkPatronResponse? Patron,
    bool Reminder,
    DateTimeOffset RegisteredAt);
