using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Returns.Adapters;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// The reads of Koha's biblio and item JSON that getting a title, listing titles, and marking a copy as lost share
/// (briefs 027 and 031).
/// </summary>
internal static class KohaTitleJson
{
    /// <summary>
    /// The <c>timestamp</c> of a biblio (brief 027, rule 4) or an item (brief 034, decision 4), at the offset from UTC
    /// that Koha wrote. A missing property
    /// and <c>null</c> give <c>null</c>. A date-time that is not in Koha's format, or has no offset, is not valid.
    /// </summary>
    public static bool TryReadTimestamp(JsonElement biblio, out DateTimeOffset? value)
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
    public static bool TryReadCheckouts(JsonElement item, out CheckoutSummary checkouts)
    {
        checkouts = new CheckoutSummary(0, null);
        var count = 0;
        if ((!IsAbsent(item, "checkouts_count")
                && !(item.GetProperty("checkouts_count") is { ValueKind: JsonValueKind.Number } number
                    && number.TryGetInt32(out count)
                    && count >= 0))
            || !TryReadDate(item, "last_checkout_date", out var lastDate))
        {
            return false;
        }

        checkouts = new CheckoutSummary(count, lastDate);
        return true;
    }

    /// <summary>
    /// The item's <c>_status</c> when it is an array of strings, kept unchanged and in Koha's order (brief 027, rule 1),
    /// otherwise <c>null</c>.
    /// </summary>
    public static List<string>? ReadStatus(JsonElement item)
    {
        if (!item.TryGetProperty("_status", out var codes) || codes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var status = new List<string>();
        foreach (var code in codes.EnumerateArray())
        {
            if (code.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            status.Add(code.GetString()!);
        }

        return status;
    }

    /// <summary>
    /// The item's embedded <c>checkout</c> (brief 031, part 3; brief 051, rule 4): <c>null</c> when it is missing or
    /// <c>null</c>, which means that the item is not on loan; otherwise an object with a positive <c>checkout_id</c>, a
    /// positive <c>patron_id</c>, and a <c>due_date</c> in Koha's format, such as <c>2026-12-27T23:59:00+08:00</c> (test
    /// Koha, 26.11, 2026-12-13). Any other value is not valid. The borrower is the embedded <c>patron</c> of the checkout,
    /// read as <see cref="KohaReturnJson.ReadPatron"/> reads it, or <c>null</c> when Koha embeds none (brief 027, rule 5).
    /// </summary>
    public static bool TryReadLoan(JsonElement item, out CopyLoan? loan)
    {
        loan = null;
        if (IsAbsent(item, "checkout"))
        {
            return true;
        }

        var checkout = item.GetProperty("checkout");
        if (checkout.ValueKind != JsonValueKind.Object
            || !TryReadNumber(checkout, "checkout_id", out var checkoutId)
            || !LoanId.TryCreate(checkoutId, out var loanId)
            || !TryReadNumber(checkout, "patron_id", out var patronNumber)
            || !PatronId.TryCreate(patronNumber, out var patronId)
            || KohaLoanJson.DateTime(checkout, "due_date") is not { } dueAt)
        {
            return false;
        }

        loan = new CopyLoan(loanId, patronId, dueAt, KohaReturnJson.ReadPatron(checkout, "patron"));
        return true;
    }

    private static bool TryReadNumber(JsonElement properties, string name, out int value)
    {
        value = 0;
        return properties.TryGetProperty(name, out var number)
            && number.ValueKind == JsonValueKind.Number
            && number.TryGetInt32(out value);
    }

    /// <summary>
    /// The named date, <c>YYYY-MM-DD</c>, such as a biblio's <c>creation_date</c> or an item's <c>acquisition_date</c>
    /// (brief 034, decision 4). A missing property and <c>null</c> give <c>null</c>. Any other value is not valid.
    /// </summary>
    public static bool TryReadDate(JsonElement properties, string name, out DateOnly? value)
    {
        value = null;
        if (IsAbsent(properties, name))
        {
            return true;
        }

        if (properties.GetProperty(name) is not { ValueKind: JsonValueKind.String } text
            || !DateOnly.TryParseExact(text.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        value = date;
        return true;
    }

    private static bool IsAbsent(JsonElement properties, string name) =>
        !properties.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null;
}
