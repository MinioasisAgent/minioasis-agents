namespace Minioasis.Application.TelegramLinks.Models;

/// <summary>
/// One Telegram chat, the number of the patron that it acts for, whether the daily loan reminder is on, and the moment of
/// the registration (brief 062, part 1).
/// </summary>
public sealed record TelegramLink(long ChatId, int PatronNumber, bool Reminder, DateTimeOffset RegisteredAt);
