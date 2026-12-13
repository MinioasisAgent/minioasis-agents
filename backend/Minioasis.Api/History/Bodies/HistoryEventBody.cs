using Minioasis.Application.History.Models;
using Minioasis.Application.History.Responses;

namespace Minioasis.Api.History.Bodies;

/// <summary>
/// One event, the schema <c>HistoryEvent</c> of <c>contracts/minioasis.openapi.json</c>. <see cref="At"/> keeps Koha's
/// offset from UTC.
/// </summary>
internal sealed record HistoryEventBody(
    DateTimeOffset At,
    string Kind,
    string? TitleId,
    string? Title,
    string? Barcode,
    HistoryPatronResponse? Patron)
{
    public static HistoryEventBody From(HistoryEventResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new HistoryEventBody(response.At, KindOf(response.Kind), response.TitleId, response.Title, response.Barcode, response.Patron);
    }

    /// <summary>The value of <c>kind</c> in the contract.</summary>
    private static string KindOf(HistoryEventKind kind) => kind switch
    {
        HistoryEventKind.CheckedOut => "checkedOut",
        HistoryEventKind.Returned => "returned",
        HistoryEventKind.Renewed => "renewed",
        HistoryEventKind.TitleAdded => "titleAdded",
        HistoryEventKind.CopyAdded => "copyAdded",
        HistoryEventKind.MarkedLost => "markedLost",
        HistoryEventKind.MarkedFound => "markedFound",
        HistoryEventKind.CopyRemoved => "copyRemoved",
        HistoryEventKind.TitleRemoved => "titleRemoved",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No such event."),
    };
}
