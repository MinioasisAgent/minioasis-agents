using Minioasis.Application.Memberships.Models;
using System.Globalization;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The value of the patron attribute <c>TERM_FEE</c>: the code of the patron type that the patron last paid for, a
/// space, and the fee with two decimal places, such as <c>ADULT 100.00</c> (brief 029, rule 11).
/// </summary>
internal static class KohaTermFeeValue
{
    public static string Format(PaidFee paidFee) =>
        $"{paidFee.PatronTypeId} {paidFee.Fee.ToString("F2", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Reads a value that <see cref="Format"/> wrote: a code that is not empty, the last space, and an amount without a
    /// sign. Anything else, <c>null</c> included, cannot be read and gives <c>null</c>.
    /// </summary>
    public static PaidFee? Parse(string? value)
    {
        var space = value?.LastIndexOf(' ') ?? -1;
        return space > 0
            && decimal.TryParse(value.AsSpan(space + 1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var fee)
                ? new PaidFee(value![..space], fee)
                : null;
    }
}
