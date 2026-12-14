using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.History.Errors;

/// <summary>
/// The errors of the history (brief 034, part 3).
/// </summary>
[ErrorDefinitions]
public static class HistoryErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("history.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("history.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidDateRange =
        new("history.invalid_date_range", ApplicationErrorCategory.Validation);
}
