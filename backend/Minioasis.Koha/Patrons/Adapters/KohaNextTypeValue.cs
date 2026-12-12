using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The value of the patron attribute <c>NEXT_TYPE</c>: the code of the booked patron type, a space, and the day it
/// starts as <c>YYYY-MM-DD</c> (brief 029, rule 7).
/// </summary>
internal static class KohaNextTypeValue
{
    private const string DateFormat = "yyyy-MM-dd";

    public static string Format(string patronTypeId, DateOnly from) =>
        $"{patronTypeId} {from.ToString(DateFormat, CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Reads a value that <see cref="Format"/> wrote: a code that is not empty, the last space, and a valid date.
    /// Anything else, <c>null</c> included, cannot be read.
    /// </summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out string? patronTypeId, out DateOnly from)
    {
        patronTypeId = null;
        from = default;
        var space = value?.LastIndexOf(' ') ?? -1;
        if (space <= 0
            || !DateOnly.TryParseExact(value.AsSpan(space + 1), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out from))
        {
            return false;
        }

        patronTypeId = value![..space];
        return true;
    }
}
