using System.Globalization;

namespace Minioasis.Application.Shared.Models;

/// <summary>
/// How the advanced searches of patrons and titles read a field (brief 025, part 3). White space around a value is
/// removed, as <see cref="string.Trim()"/> removes it, and a value that is missing, <c>null</c>, or empty after that is
/// not filled.
/// </summary>
internal static class AdvancedSearchInput
{
    /// <summary>The most characters, counted as UTF-16 code units, that a text field may have after trimming.</summary>
    public const int MaximumLength = 100;

    /// <summary>The trimmed value, or <c>null</c> when it is not filled.</summary>
    public static string? Filled(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>Whether a filled text has more than <see cref="MaximumLength"/> characters.</summary>
    public static bool IsTooLong(string? filled) => filled?.Length > MaximumLength;

    /// <summary>The words of a filled text, split at white space.</summary>
    public static string[] Words(string filled) => filled.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Reads a pair of dates. Each is not filled, or is written exactly as <c>YYYY-MM-DD</c> with ASCII digits. Returns
    /// <c>false</c> when a filled date is written otherwise or is not a calendar date.
    /// </summary>
    public static bool TryDateRange(string? from, string? to, out SearchDateRange range)
    {
        range = SearchDateRange.None;
        if (!TryDate(from, out var first) || !TryDate(to, out var last))
        {
            return false;
        }

        range = new SearchDateRange(first, last);
        return true;
    }

    private static bool TryDate(string? value, out DateOnly? date)
    {
        date = null;
        if (Filled(value) is not { } text)
        {
            return true;
        }

        if (text is not { Length: 10 }
            || text[4] != '-'
            || text[7] != '-'
            || !text.Where((_, index) => index is not (4 or 7)).All(char.IsAsciiDigit)
            || !DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }
}
