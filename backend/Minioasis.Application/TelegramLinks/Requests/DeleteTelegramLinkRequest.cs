namespace Minioasis.Application.TelegramLinks.Requests;

/// <summary>The input to remove the link of a Telegram chat: the chat ID of the route, not yet validated.</summary>
public sealed record DeleteTelegramLinkRequest(string ChatId);
