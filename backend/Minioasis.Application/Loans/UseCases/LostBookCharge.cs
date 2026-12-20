using Minioasis.Application.Fines.UseCases;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// What a patron owes for a lost book (brief 039, part 3): the copy's price times the multiple of the setting
/// <c>MINIOASIS_LOST_BOOK_PRICE_MULTIPLE</c> (rule 6). Api builds it from the setting.
/// </summary>
public sealed class LostBookCharge
{
    private const decimal LowestMultiple = 1m;
    private const decimal HighestMultiple = 10m;
    private const int MostDecimals = 2;

    private LostBookCharge(decimal multiple)
    {
        Multiple = multiple;
    }

    public decimal Multiple
    {
        get;
    }

    /// <summary>
    /// Rule 6: accepts a number from 1 to 10 with at most two decimals, such as <c>2</c> or <c>1.25</c>, written with
    /// ASCII digits and an optional decimal point. A sign, white space, a thousands separator, and an exponent are
    /// refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out LostBookCharge? charge)
    {
        charge = !string.IsNullOrEmpty(text)
            && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var multiple)
            && multiple is >= LowestMultiple and <= HighestMultiple
            && multiple.Scale <= MostDecimals
                ? new LostBookCharge(multiple)
                : null;
        return charge is not null;
    }

    /// <summary>
    /// The charge for a copy of <paramref name="price"/>: the price times the multiple, rounded to two decimal places as
    /// the fines are (brief 022, rule 2), or <c>null</c> when the copy has no price above 0 (brief 031, rule 1).
    /// </summary>
    public decimal? For(decimal? price) =>
        price is > 0m and var value ? FinesRules.Round(value * Multiple) : null;
}
