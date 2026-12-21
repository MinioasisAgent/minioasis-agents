using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.History.Errors;

/// <summary>
/// The errors of the history (brief 034, part 3, brief 049, part 3, and brief 053, part 3).
/// </summary>
public static class HistoryErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidPage =
        new("history.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidDateRange =
        new("history.invalid_date_range", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidCardNumber =
        new("history.invalid_card_number", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition PatronNotFound =
        new("history.patron_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition CopyNotFound =
        new("history.copy_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition TooManyCopies =
        new("history.too_many_copies", ApplicationErrorCategory.Validation);
}
