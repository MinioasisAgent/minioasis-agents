namespace Minioasis.Application.TelegramLinks.Models;

/// <summary>
/// Finds the link of <paramref name="ChatId"/> and the links of the patron <paramref name="PatronNumber"/> (brief 062,
/// rule 3). A value that is <c>null</c> finds nothing, so a filter with neither finds no link.
/// </summary>
public sealed record TelegramLinkFilter(long? ChatId, int? PatronNumber);
