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
        // The value of kind in the contract.
        var kind = response.Kind switch
        {
            HistoryEventKind.CheckedOut => "checkedOut",
            HistoryEventKind.Returned => "returned",
            HistoryEventKind.Renewed => "renewed",
            HistoryEventKind.TitleAdded => "titleAdded",
            HistoryEventKind.CopyAdded => "copyAdded",
            HistoryEventKind.MarkedLost => "markedLost",
            HistoryEventKind.MarkedFound => "markedFound",
            HistoryEventKind.Withdrawn => "withdrawn",
            HistoryEventKind.PutBack => "putBack",
            HistoryEventKind.CopyRemoved => "copyRemoved",
            HistoryEventKind.TitleRemoved => "titleRemoved",
            _ => throw new ArgumentOutOfRangeException(nameof(response), response.Kind, "No such event."),
        };
        return new HistoryEventBody(response.At, kind, response.TitleId, response.Title, response.Barcode, response.Patron);
    }
}
