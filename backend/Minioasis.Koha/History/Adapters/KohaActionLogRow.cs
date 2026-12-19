using Minioasis.Application.History.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Json;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.History.Adapters;

/// <summary>
/// Reads one row of Koha's log, <c>action_logs</c>, as an event (brief 034, part 3, "Which log rows are events"). Every
/// read goes through <see cref="ReadableJson"/>, so no read throws.
/// </summary>
/// <remarks>
/// The shapes are those of the test Koha (26.11, 2026-12-13): a row's <c>timestamp</c> is RFC 3339 with Koha's offset,
/// and <c>object</c> is a number. <c>info</c> of <c>ISSUE</c> and <c>RENEWAL</c> is a JSON object with
/// <c>itemnumber</c>, and of <c>RETURN</c> the item number alone. <c>diff</c> is a JSON object whose <c>D</c> holds
/// each changed column: the removal of an item holds <c>barcode</c> and <c>biblionumber</c> under <c>R</c>, such as
/// <c>{"D":{"barcode":{"R":"CHK033-0001"},"biblionumber":{"R":"294"}}}</c>; the removal of a biblio holds the record
/// as MARC-in-JSON under <c>_marc.R</c>; and a change of an item's lost status holds <c>itemlost</c> with
/// <c>O</c> and <c>N</c>, such as <c>{"D":{"itemlost":{"O":0,"N":1}}}</c>.
/// </remarks>
internal static class KohaActionLogRow
{
    /// <summary>
    /// The event of the row, or <c>null</c> when the row is not one of the events of rule 3 or has no
    /// <c>timestamp</c> in Koha's format. Koha compares <c>module</c>, <c>action</c>, and <c>info</c> without regard to
    /// letter case, so this read does too. A number that cannot be read, such as the copy of a loan, is <c>null</c>.
    /// </summary>
    public static LoggedEvent? Read(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = ReadableJson.Properties(row);
        if (KohaLoanJson.DateTime(properties, "timestamp") is not { } at)
        {
            return null;
        }

        var module = ReadableJson.Text(properties, "module")?.ToUpperInvariant();
        var action = ReadableJson.Text(properties, "action")?.ToUpperInvariant();
        var info = ReadableJson.Text(properties, "info") ?? string.Empty;
        var number = properties.TryGetValue("object", out var target) ? PositiveNumber(target) : null;
        var diff = ReadableJson.Text(properties, "diff");
        return (module, action) switch
        {
            ("CIRCULATION", "ISSUE") => new LoggedEvent(at, HistoryEventKind.CheckedOut, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CIRCULATION", "RETURN") => new LoggedEvent(at, HistoryEventKind.Returned, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CIRCULATION", "RENEWAL") => new LoggedEvent(at, HistoryEventKind.Renewed, CopyNumber: CirculationCopy(info), PatronNumber: number),
            ("CATALOGUING", "ADD") when IsTitle(info) => new LoggedEvent(at, HistoryEventKind.TitleAdded, TitleNumber: number),
            ("CATALOGUING", "ADD") when IsCopy(info) => new LoggedEvent(at, HistoryEventKind.CopyAdded, CopyNumber: number),
            ("CATALOGUING", "DELETE") when IsTitle(info) => new LoggedEvent(at, HistoryEventKind.TitleRemoved, RemovedTitle: RemovedTitle(diff)),
            ("CATALOGUING", "DELETE") when IsCopy(info) => RemovedCopy(at, number, diff),
            ("CATALOGUING", "MODIFY") when info.StartsWith("item", StringComparison.OrdinalIgnoreCase) => LostOrFound(at, number, diff),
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
            ReadableJson.Properties(root).TryGetValue("itemnumber", out var item) ? PositiveNumber(item) : null);
    }

    /// <summary>
    /// The removal of a copy: its number, and the barcode and the title number that its <c>diff</c> holds (rule 4).
    /// </summary>
    private static LoggedEvent RemovedCopy(DateTimeOffset at, int? copyNumber, string? diff)
    {
        var barcode = Removed(diff, "barcode") is { } value ? ReadableJson.Text(value) : null;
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
            || !ReadableJson.Properties(record).TryGetValue("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object
                || !ReadableJson.Properties(field).TryGetValue("245", out var content))
            {
                continue;
            }

            if (content.ValueKind != JsonValueKind.Object
                || !ReadableJson.Properties(content).TryGetValue("subfields", out var subfields)
                || subfields.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            return subfields.EnumerateArray()
                .Where(subfield => subfield.ValueKind == JsonValueKind.Object)
                .Select(subfield => ReadableJson.Text(ReadableJson.Properties(subfield), "a"))
                .FirstOrDefault(text => text is not null) is { Length: > 0 } title
                ? title
                : null;
        }

        return null;
    }

    /// <summary>
    /// A change of a copy's lost status: <c>itemlost</c>'s new value <c>N</c> above 0 is "Marked lost", and 0 is
    /// "Marked found". A row without a readable <c>N</c> is no event (<c>null</c>).
    /// </summary>
    private static LoggedEvent? LostOrFound(DateTimeOffset at, int? copyNumber, string? diff)
    {
        var lost = WithObject(diff, root =>
            Change(root, "itemlost") is { } change
            && ReadableJson.Properties(change).TryGetValue("N", out var value)
                ? WholeNumber(value)
                : null);
        return lost switch
        {
            > 0 => new LoggedEvent(at, HistoryEventKind.MarkedLost, CopyNumber: copyNumber),
            0 => new LoggedEvent(at, HistoryEventKind.MarkedFound, CopyNumber: copyNumber),
            _ => null,
        };
    }

    /// <summary>The value <c>R</c> of the removed column <paramref name="name"/> in a <c>diff</c>, cloned, or <c>null</c>.</summary>
    private static JsonElement? Removed(string? diff, string name) =>
        WithObject<JsonElement?>(diff, root =>
            Change(root, name) is { } change && ReadableJson.Properties(change).TryGetValue("R", out var value)
                ? value.Clone()
                : null);

    /// <summary>The change of the column <paramref name="name"/> under <c>D</c> of a <c>diff</c>, or <c>null</c>.</summary>
    private static JsonElement? Change(JsonElement root, string name) =>
        ReadableJson.Properties(root).TryGetValue("D", out var changes)
        && changes.ValueKind == JsonValueKind.Object
        && ReadableJson.Properties(changes).TryGetValue(name, out var change)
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
        JsonValueKind.String when int.TryParse(ReadableJson.Text(value), NumberStyles.None, CultureInfo.InvariantCulture, out var number) => number,
        _ => null,
    };

    private static int? PositiveNumber(JsonElement value) => WholeNumber(value) is > 0 and var number ? number : null;
}
