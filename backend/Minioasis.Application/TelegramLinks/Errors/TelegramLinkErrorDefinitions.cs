using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.TelegramLinks.Errors;

/// <summary>
/// The errors of the Telegram links (brief 062, part 3). The failure of the database is logged only, never shown to a
/// client: Api masks it (ER-006).
/// </summary>
public static class TelegramLinkErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidPage =
        new("telegram_links.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("telegram_links.invalid_search", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("telegram_links.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("telegram_links.not_found", ApplicationErrorCategory.NotFound);

    /// <summary>The database failed, timed out, or is not configured: answered as a masked 503.</summary>
    public static readonly ApplicationErrorDefinition DatabaseUnavailable =
        new("telegram_links.database_unavailable", ApplicationErrorCategory.DependencyUnavailable);
}
