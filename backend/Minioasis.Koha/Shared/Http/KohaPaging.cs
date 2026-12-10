using Minioasis.Application.Shared.Models;
using System.Globalization;

namespace Minioasis.Koha.Shared.Http;

/// <summary>
/// How a list that Koha reads one page at a time is asked for and counted (EX-014): Koha's <c>_page</c> and
/// <c>_per_page</c> take the page as they are, and the header <c>X-Total-Count</c> holds the number of all entries
/// (test Koha, 26.11, 2026-12-10).
/// </summary>
internal static class KohaPaging
{
    private const string TotalCountHeader = "X-Total-Count";

    /// <summary>The query parameters of the page, without a leading <c>&amp;</c>.</summary>
    public static string Query(ListPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return string.Create(CultureInfo.InvariantCulture, $"_page={page.Number}&_per_page={page.Size}");
    }

    /// <summary>
    /// The number of all entries, or <c>null</c> when the header is missing, occurs more than once, or is not a whole
    /// number of 0 or more. The caller reports <c>null</c> as an invalid response (ER-010).
    /// </summary>
    public static int? TotalCount(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return response.Headers.TryGetValues(TotalCountHeader, out var values)
            && values.ToList() is [var value]
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var total)
                ? total
                : null;
    }
}
