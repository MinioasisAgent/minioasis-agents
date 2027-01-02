using Minioasis.Application.Money.Models;
using Minioasis.Koha.Loans.Adapters;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Minioasis.Koha.Money.Adapters;

/// <summary>
/// Reads one row of Koha's log, <c>action_logs</c>, of the module <c>FINES</c> and the action <c>CREATE</c> as a money
/// entry (brief 061, rule 7).
/// </summary>
/// <remarks>
/// <para>
/// The row's <c>info</c> is the entry as Perl's <c>Data::Dumper</c> writes it, such as <c>$VAR1 = { 'amount' => -50,
/// 'credit_type_code' => 'PAYMENT', 'note' => '', 'itemnumber' => undef };</c>. On the test Koha (26.11, 2027-01-01),
/// 4,343 rows showed this form: the keys come in any order and in single quotes; a whole number of up to nine digits is
/// bare, and any other amount is in single quotes, such as <c>'50.000000'</c>; a credit's amount is negative; and no value
/// is a nested structure. A text of ASCII characters is in single quotes, with <c>\'</c> and <c>\\</c>. A text with any
/// other character is in double quotes, with <c>\x{6ca1}</c> and with a backslash before <c>"</c>, <c>\</c>, <c>$</c>,
/// and <c>@</c>. Both hold line breaks as they are.
/// </para>
/// <para>
/// So the text is read from its first to its last character, and a backslash hides the character after it. A note is
/// passed over as one value, and no word in it is read as a key, a type, or an amount. The row is never logged, because
/// it holds the note.
/// </para>
/// </remarks>
internal static partial class KohaMoneyLogRow
{
    private const string Quoted = """(?>'(?>[^'\\]+|\\.)*'|"(?>[^"\\]+|\\.)*")""";

    /// <summary>
    /// Returns whether the row can be read. <paramref name="entry"/> is the money entry, or <c>null</c> for a row that can
    /// be read but has another type: Koha's filter compares the whole text, so a word in a note can match it.
    /// </summary>
    public static bool TryRead(JsonElement row, out LoggedMoneyEntry? entry)
    {
        entry = null;
        if (!row.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.String
            || Dump().Match(info.GetString()!) is not { Success: true } match)
        {
            return false;
        }

        var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in match.Groups["key"].Captures.Zip(match.Groups["value"].Captures))
        {
            fields[Unquoted(key.Value)!] = Unquoted(value.Value);
        }

        if ((fields.GetValueOrDefault("debit_type_code") ?? fields.GetValueOrDefault("credit_type_code")) is not { } type)
        {
            return false;
        }

        if (!MoneyEntryTypes.All.Contains(type))
        {
            return true;
        }

        if (!decimal.TryParse(fields.GetValueOrDefault("amount"), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || KohaLoanJson.DateTime(row, "timestamp") is not { } at
            || !row.TryGetProperty("object", out var patron)
            || patron.ValueKind != JsonValueKind.Number
            || !patron.TryGetInt32(out var patronNumber)
            || patronNumber <= 0)
        {
            return false;
        }

        entry = new LoggedMoneyEntry(at, type, Math.Abs(amount), patronNumber);
        return true;
    }

    /// <summary>
    /// A value without its quotation marks, or <c>null</c> for a bare <c>undef</c>. Its escapes stay as they are, because
    /// no type and no amount has one.
    /// </summary>
    private static string? Unquoted(string text) =>
        text[0] is '\'' or '"' ? text[1..^1]
        : text == "undef" ? null
        : text;

    [GeneratedRegex(
        $$"""^\$VAR1\s*=\s*\{\s*(?>(?<key>{{Quoted}})\s*=>\s*(?<value>undef|-?[0-9.]+|{{Quoted}})\s*(?:,\s*|(?=\})))*\}\s*;\s*\z""",
        RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Dump();
}
