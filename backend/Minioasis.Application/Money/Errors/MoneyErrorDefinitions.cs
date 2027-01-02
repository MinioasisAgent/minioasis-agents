using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Money.Errors;

/// <summary>
/// The errors of the page "Money" that a client can act on (brief 061, part 3).
/// </summary>
public static class MoneyErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidPage =
        new("money.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidDateRange =
        new("money.invalid_date_range", ApplicationErrorCategory.Validation);
}
