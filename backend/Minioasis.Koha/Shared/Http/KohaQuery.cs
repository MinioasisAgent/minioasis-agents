using Minioasis.Application.Shared.Models;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Shared.Http;

/// <summary>
/// The conditions that the searches put in Koha's query parameter <c>q</c>.
/// </summary>
internal static class KohaQuery
{
    /// <summary>
    /// A <c>-like</c> condition that the value contains <paramref name="text"/>. The backslash, <c>%</c>, and <c>_</c> of
    /// the text are escaped with a backslash, so that each matches only itself (test Koha, 26.11, 2026-12-08). Koha
    /// compares without regard to letter case (test Koha, 26.11, 2026-12-10).
    /// </summary>
    public static JsonObject Contains(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var escaped = text
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        return new JsonObject { ["-like"] = $"%{escaped}%" };
    }

    /// <summary>
    /// A <c>-regexp</c> condition that a title's <c>collection_title</c>, which holds its tags' numbers joined with
    /// <c>" | "</c>, holds one of <paramref name="numbers"/> as a whole number between separators (brief 032,
    /// decision 4). The title search and the use check of a tag (brief 033, part 3) both use it.
    /// </summary>
    public static JsonObject HoldsTag(IEnumerable<int> numbers)
    {
        ArgumentNullException.ThrowIfNull(numbers);

        var alternatives = string.Join('|', numbers.Select(number => number.ToString(CultureInfo.InvariantCulture)));
        return new JsonObject { ["-regexp"] = $"(^| [|] )({alternatives})( [|] |$)" };
    }

    /// <summary>
    /// A condition that a date is from <see cref="SearchDateRange.From"/> to <see cref="SearchDateRange.To"/>, both
    /// included, with <c>&gt;=</c> and <c>&lt;=</c> on the dates written as <c>YYYY-MM-DD</c> (brief 025, rule 2). A date
    /// that is absent gives no comparison. Koha compares a plain date column such as <c>date_enrolled</c> or
    /// <c>creation_date</c> in this way (test Koha, 26.11, 2026-12-11).
    /// </summary>
    public static JsonObject Between(SearchDateRange range)
    {
        ArgumentNullException.ThrowIfNull(range);

        var condition = new JsonObject();
        if (range.From is { } from)
        {
            condition[">="] = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (range.To is { } to)
        {
            condition["<="] = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return condition;
    }
}
