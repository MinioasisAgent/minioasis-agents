namespace Minioasis.Application.TelegramLinks.Responses;

/// <summary>
/// The link that was removed: its chat, the patron's number, and the patron's card number, which is <c>null</c> when the
/// library system did not give it. Api writes them in the log line of the removal (brief 062, rule 7).
/// </summary>
public sealed record TelegramLinkDeletedResponse(long ChatId, int PatronNumber, string? CardNumber);
