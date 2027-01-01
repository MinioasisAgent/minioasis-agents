namespace Minioasis.Application.TelegramLinks.Responses;

/// <summary>
/// The patron of a Telegram link: the number as a decimal string, the card number as the library system holds it, and
/// the name as in the history (brief 049, rule 4).
/// </summary>
public sealed record TelegramLinkPatronResponse(string Id, string? CardNumber, string? Name);
