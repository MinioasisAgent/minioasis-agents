using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Json;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// The reads of Koha's biblio and item JSON that getting a title and listing titles share (brief 027). Every read goes
/// through <see cref="ReadableJson"/> or <see cref="KohaLoanJson"/>, so no read throws.
/// </summary>
internal static class KohaTitleJson
{
    /// <summary>
    /// The biblio's <c>timestamp</c>, at the offset from UTC that Koha wrote (brief 027, rule 4). A missing property
    /// and <c>null</c> give <c>null</c>. A date-time that is not in Koha's format, or has no offset, is not valid.
    /// </summary>
    public static bool TryReadTimestamp(IReadOnlyDictionary<string, JsonElement> biblio, out DateTimeOffset? value)
    {
        value = null;
        if (IsAbsent(biblio, "timestamp"))
        {
            return true;
        }

        value = KohaLoanJson.DateTime(biblio, "timestamp");
        return value is not null;
    }

    /// <summary>
    /// The item's checkouts (brief 027, rule 2): <c>checkouts_count</c>, a whole number of 0 or more, or 0 when it is
    /// missing or <c>null</c>; and <c>last_checkout_date</c>, a date <c>YYYY-MM-DD</c>, or <c>null</c> when it is
    /// missing or <c>null</c>. Any other value is not valid.
    /// </summary>
    public static bool TryReadCheckouts(IReadOnlyDictionary<string, JsonElement> item, out CheckoutSummary checkouts)
    {
        checkouts = new CheckoutSummary(0, null);
        if (!TryReadCount(item, out var count) || !TryReadDate(item, "last_checkout_date", out var lastDate))
        {
            return false;
        }

        checkouts = new CheckoutSummary(count, lastDate);
        return true;
    }

    private static bool TryReadCount(IReadOnlyDictionary<string, JsonElement> item, out int count)
    {
        count = 0;
        if (IsAbsent(item, "checkouts_count"))
        {
            return true;
        }

        return item["checkouts_count"] is { ValueKind: JsonValueKind.Number } number
            && number.TryGetInt32(out count)
            && count >= 0;
    }

    private static bool TryReadDate(IReadOnlyDictionary<string, JsonElement> properties, string name, out DateOnly? value)
    {
        value = null;
        if (IsAbsent(properties, name))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(ReadableJson.Text(properties, name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        value = date;
        return true;
    }

    private static bool IsAbsent(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        !properties.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null;
}
