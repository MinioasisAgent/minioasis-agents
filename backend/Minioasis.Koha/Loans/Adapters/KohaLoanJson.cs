using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// The reads of Koha's item and checkout JSON that checking out a book, listing a patron's loans, and renewing a loan
/// share (briefs 007 and 021).
/// </summary>
internal static class KohaLoanJson
{
    public const string EmbedHeader = "x-koha-embed";

    /// <summary>
    /// The date-time formats that Koha writes, RFC 3339 with seconds and an offset from UTC, such as
    /// <c>2026-12-09T00:21:46+08:00</c> (test Koha, 26.11). A date-time without an offset is not accepted, because its
    /// time zone would be unknown.
    /// </summary>
    private static readonly string[] DateTimeFormats = ["yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss'Z'"];

    /// <summary>
    /// An item with a positive <c>item_id</c>. The barcode is its <c>external_id</c>; the title and the number of the
    /// title come from the embedded <c>biblio</c>, and are <c>null</c> when Koha embeds none. A barcode or a title that
    /// is missing, empty, or not a string is <c>null</c>. The price is read as <see cref="TryReadPrice"/> reads it.
    /// The item is on loan when its <c>checked_out_date</c> is a string, and damaged when its <c>damaged_status</c> is a
    /// number other than 0 (brief 044, rule 2); Koha writes <c>null</c> and 0 for an item that is neither. Anything that
    /// is not such an item is <c>null</c>.
    /// </summary>
    public static KohaLoanItem? ReadItem(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (PositiveNumber(item, "item_id") is not { } number
            || !ItemId.TryCreate(number, out var itemId)
            || !TryReadPrice(item, out var price))
        {
            return null;
        }

        var hasBiblio = item.TryGetProperty("biblio", out var biblio) && biblio.ValueKind == JsonValueKind.Object;
        return new KohaLoanItem(
            itemId,
            hasBiblio ? PositiveNumber(biblio, "biblio_id") : null,
            TextOrNull(item, "external_id"),
            hasBiblio ? TextOrNull(biblio, "title") : null,
            price,
            item.TryGetProperty("checked_out_date", out var checkedOut) && checkedOut.ValueKind == JsonValueKind.String,
            item.TryGetProperty("damaged_status", out var damaged) && damaged.ValueKind == JsonValueKind.Number
                && !(damaged.TryGetDecimal(out var damagedStatus) && damagedStatus == 0));
    }

    /// <summary>
    /// The loan of a Koha checkout object and the item it lends: the checkout's positive <c>checkout_id</c>, its
    /// <c>checkout_date</c> and <c>due_date</c> in Koha's format, and its <c>renewals_count</c> (brief 021, rule 9).
    /// <c>null</c> when one of them is missing or cannot be used.
    /// </summary>
    public static CurrentLoan? Loan(JsonElement checkout, KohaLoanItem item) => Loan(checkout, item.Copy);

    /// <summary>The loan of a Koha checkout object and the copy it lends, as <see cref="Loan(JsonElement, KohaLoanItem)"/> reads it.</summary>
    public static CurrentLoan? Loan(JsonElement checkout, LoanCopy copy)
    {
        return PositiveNumber(checkout, "checkout_id") is { } number
            && LoanId.TryCreate(number, out var loanId)
            && DateTime(checkout, "checkout_date") is { } checkedOutAt
            && DateTime(checkout, "due_date") is { } dueAt
            && RenewalsCount(checkout) is { } renewals
                ? new CurrentLoan(loanId, copy.ItemId, copy.BibliographicRecordId, copy.Barcode, copy.Title, checkedOutAt, dueAt, renewals, copy.Price)
                : null;
    }

    /// <summary>
    /// The checkout's <c>renewals_count</c> when it is a JSON number that is a whole number from 0 to 2147483647, and
    /// otherwise <c>null</c>. Koha's database never holds a null count, so a null is not usable either.
    /// </summary>
    public static int? RenewalsCount(JsonElement checkout) =>
        checkout.TryGetProperty("renewals_count", out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var count)
        && count >= 0
            ? count
            : null;

    /// <summary>
    /// The named date-time of a JSON object, at the offset that Koha wrote, or <c>null</c> when it is missing or not
    /// in one of Koha's formats.
    /// </summary>
    public static DateTimeOffset? DateTime(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var property)
        && property.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParseExact(property.GetString(), DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value
            : null;

    /// <summary>
    /// The item's <c>replacement_price</c>, its price (brief 031, rule 1): a JSON number above 0, such as <c>45.9</c>
    /// (test Koha, 26.11, 2026-12-13). A missing property, <c>null</c>, and a number of 0 or less are no price
    /// (<c>null</c>). Any other value is not valid.
    /// </summary>
    public static bool TryReadPrice(JsonElement item, out decimal? price)
    {
        price = null;
        if (!item.TryGetProperty("replacement_price", out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number))
        {
            return false;
        }

        price = number > 0 ? number : null;
        return true;
    }

    /// <summary>Whether a 404 answer's <c>error_code</c> is <c>not_found</c>.</summary>
    public static bool IsNotFound(JsonDocument? error) =>
        error?.RootElement is { ValueKind: JsonValueKind.Object } root
        && root.TryGetProperty("error_code", out var code)
        && code.ValueKind == JsonValueKind.String
        && code.GetString() == "not_found";

    private static int? PositiveNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    private static string? TextOrNull(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
