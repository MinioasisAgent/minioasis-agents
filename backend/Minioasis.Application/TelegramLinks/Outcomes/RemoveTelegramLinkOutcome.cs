namespace Minioasis.Application.TelegramLinks.Outcomes;

/// <summary>What can happen when the link of a Telegram chat is removed.</summary>
public enum RemoveTelegramLinkOutcome
{
    /// <summary>The link existed, and it is deleted.</summary>
    Removed = 1,

    /// <summary>No link has the chat ID.</summary>
    NotFound,

    /// <summary>The database failed, timed out, or is not configured.</summary>
    Unavailable,
}
