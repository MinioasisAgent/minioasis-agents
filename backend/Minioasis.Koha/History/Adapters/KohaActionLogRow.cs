using Minioasis.Application.History.Models;
using Minioasis.Koha.Loans.Adapters;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.History.Adapters;

/// <summary>
/// Reads one row of Koha's log, <c>action_logs</c>, as an event (brief 034, part 3, "Which log rows are events", and
/// brief 055, rule 4).
/// </summary>
/// <remarks>
/// The shapes are those of the test Koha (26.11, 2026-12-13): a row's <c>timestamp</c> is RFC 3339 with Koha's offset,
/// and <c>object</c> is a number. <c>info</c> of <c>ISSUE</c> and <c>RENEWAL</c> is a JSON object with
/// <c>itemnumber</c>, and of <c>RETURN</c> the item number alone. <c>diff</c> is a JSON object whose <c>D</c> holds
/// each changed column: the removal of an item holds <c>barcode</c> and <c>biblionumber</c> under <c>R</c>, such as
/// <c>{"D":{"barcode":{"R":"CHK033-0001"},"biblionumber":{"R":"294"}}}</c>; the removal of a biblio holds the record
/// as MARC-in-JSON under <c>_marc.R</c>; and a change of an item's lost status holds <c>itemlost</c> with
/// <c>O</c> and <c>N</c>, such as <c>{"D":{"itemlost":{"O":0,"N":1}}}</c>. A withdrawal holds <c>withdrawn</c> in the
/// same way (test Koha, 26.11, 2026-12-23).
/// </remarks>
internal static class KohaActionLogRow
{
    /// <summary>
    /// The event of the row, or <c>null</c> when the row is not one of these events or has no
    /// <c>timestamp</c> in Koha's format. Koha compares <c>module</c>, <c>action</c>, and <c>info</c> without regard to
    /// letter case, so this read does too. A number that cannot be read, such as the copy of a loan, is <c>null</c>.
    /// </summary>
    public static LoggedEvent? Read(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object || KohaLoanJson.DateTime(row, "timestamp") is not { } at)
        {
            return null;
        }

        var module = Text(row, "module")?.ToUpperInvariant();
        var action = Text(row, "action")?.ToUpperInvariant();
        var info = Text(row, "info") ?? string.Empty;
        var number = row.TryGetProperty("object", out var target) ? PositiveNumber(target) : null;
        var diff = Text(row, "diff");
        return (module, action) switch
        {
            ("CIRCULATION", "ISSUE") => new LoggedEvent(at, HistoryEventKind.CheckedOut, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CIRCULATION", "RETURN") => new LoggedEvent(at, HistoryEventKind.Returned, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CIRCULATION", "RENEWAL") => new LoggedEvent(at, HistoryEventKind.Renewed, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CATALOGUING", "ADD") when IsTitle(info) => new LoggedEvent(at, HistoryEventKind.TitleAdded, TitleNumber: number),
            ("CATALOGUING", "ADD") when IsCopy(info) => new LoggedEvent(at, HistoryEventKind.CopyAdded, CopyNumber: number),
            ("CATALOGUING", "DELETE") when IsTitle(info) => new LoggedEvent(at, HistoryEventKind.TitleRemoved, RemovedTitle: RemovedTitle(diff)),
            ("CATALOGUING", "DELETE") when IsCopy(info) => RemovedCopy(at, number, diff),
            ("CATALOGUING", "MODIFY") when info.StartsWith("item", StringComparison.OrdinalIgnoreCase) => ChangedCopy(at, number, diff),
            _ => null,
        };
    }

    private static bool IsTitle(string info) => info.StartsWith("biblio", StringComparison.OrdinalIgnoreCase);

    private static bool IsCopy(string info) => string.Equals(info, "item", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The copy of a loan, a return, or a renewal: <c>info</c> as a whole number, or the <c>itemnumber</c> of
    /// <c>info</c> as a JSON object, or <c>null</c>.
    /// </summary>
    private static int? CirculationCopy(string info)
    {
        if (int.TryParse(info.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return number > 0 ? number : null;
        }

        return WithObject(info, root =>
            root.TryGetProperty("itemnumber", out var item) ? PositiveNumber(item) : null);
    }

    /// <summary>
    /// The removal of a copy: its number, and the barcode and the title number that its <c>diff</c> holds (rule 4).
    /// </summary>
    private static LoggedEvent RemovedCopy(DateTimeOffset at, int? copyNumber, string? diff)
    {
        var barcode = Removed(diff, "barcode") is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
        var titleNumber = Removed(diff, "biblionumber") is { } title ? PositiveNumber(title) : null;
        return new LoggedEvent(
            at,
            HistoryEventKind.CopyRemoved,
            CopyNumber: copyNumber,
            TitleNumber: titleNumber,
            RemovedBarcode: barcode is { Length: > 0 } ? barcode : null);
    }

    /// <summary>
    /// The title of a removed title: the first <c>$a</c> of the first <c>245</c> of the record in its <c>diff</c>
    /// (rule 4), or <c>null</c>.
    /// </summary>
    private static string? RemovedTitle(string? diff)
    {
        if (Removed(diff, "_marc") is not { ValueKind: JsonValueKind.Object } record
            || !record.TryGetProperty("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object
                || !field.TryGetProperty("245", out var content))
            {
                continue;
            }

            if (content.ValueKind != JsonValueKind.Object
                || !content.TryGetProperty("subfields", out var subfields)
                || subfields.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            return subfields.EnumerateArray()
                .Where(subfield => subfield.ValueKind == JsonValueKind.Object)
                .Select(subfield => Text(subfield, "a"))
                .FirstOrDefault(text => text is not null) is { Length: > 0 } title
                ? title
                : null;
        }

        return null;
    }

    /// <summary>
    /// A change of a copy's lost status: <c>itemlost</c>'s new value <c>N</c> above 0 is "Marked lost", and 0 is
    /// "Marked found". Without a change of <c>itemlost</c>, a change of <c>withdrawn</c>: <c>N</c> above 0 is
    /// "Withdrawn", and 0 is "Put back" (brief 055, rule 4). A row without a readable <c>N</c> is no event
    /// (<c>null</c>).
    /// </summary>
    private static LoggedEvent? ChangedCopy(DateTimeOffset at, int? copyNumber, string? diff)
    {
        var kind = WithObject<HistoryEventKind?>(diff, root =>
            Change(root, "itemlost") is { } lost ? KindOf(lost, HistoryEventKind.MarkedLost, HistoryEventKind.MarkedFound)
            : Change(root, "withdrawn") is { } withdrawn ? KindOf(withdrawn, HistoryEventKind.Withdrawn, HistoryEventKind.PutBack)
            : null);
        return kind is { } known ? new LoggedEvent(at, known, CopyNumber: copyNumber) : null;
    }

    /// <summary>
    /// <paramref name="aboveZero"/> or <paramref name="zero"/>, as the new value <c>N</c> of <paramref name="change"/> is,
    /// or <c>null</c> when <c>N</c> cannot be read.
    /// </summary>
    private static HistoryEventKind? KindOf(JsonElement change, HistoryEventKind aboveZero, HistoryEventKind zero) =>
        change.TryGetProperty("N", out var value) && WholeNumber(value) is { } number
            ? number > 0 ? aboveZero : zero
            : null;

    /// <summary>The value <c>R</c> of the removed column <paramref name="name"/> in a <c>diff</c>, cloned, or <c>null</c>.</summary>
    private static JsonElement? Removed(string? diff, string name) =>
        WithObject<JsonElement?>(diff, root =>
            Change(root, name) is { } change && change.TryGetProperty("R", out var value)
                ? value.Clone()
                : null);

    /// <summary>The change of the column <paramref name="name"/> under <c>D</c> of a <c>diff</c>, or <c>null</c>.</summary>
    private static JsonElement? Change(JsonElement root, string name) =>
        root.TryGetProperty("D", out var changes)
        && changes.ValueKind == JsonValueKind.Object
        && changes.TryGetProperty(name, out var change)
        && change.ValueKind == JsonValueKind.Object
            ? change
            : null;

    /// <summary>
    /// Parses <paramref name="text"/> as a JSON object and reads it with <paramref name="read"/>, or returns the default
    /// when it is not one.
    /// </summary>
    private static T? WithObject<T>(string? text, Func<JsonElement, T?> read)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object ? read(document.RootElement) : default;
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <summary>A whole number of 0 or more, written as a JSON number or as a string of digits, or <c>null</c>.</summary>
    private static int? WholeNumber(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetInt32(out var number) && number >= 0 => number,
        JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) => number,
        _ => null,
    };

    private static int? PositiveNumber(JsonElement value) => WholeNumber(value) is > 0 and var number ? number : null;

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
