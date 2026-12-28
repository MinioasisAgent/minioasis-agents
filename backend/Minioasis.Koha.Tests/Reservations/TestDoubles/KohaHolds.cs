using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Reservations.TestDoubles;

/// <summary>
/// Koha's holds and items as the test Koha (26.11) sent them on 2026-12-11, cut to the fields that Minioasis reads and a
/// few that it ignores.
/// </summary>
internal static class KohaHolds
{
    public static JsonObject Hold(
        int holdId = 36,
        int patronId = 42,
        int biblioId = 977,
        string? status = null,
        int priority = 1,
        int? itemId = null,
        string holdDate = "2026-12-11",
        string? expirationDate = null) =>
        new()
        {
            ["hold_id"] = holdId,
            ["patron_id"] = patronId,
            ["biblio_id"] = biblioId,
            ["item_id"] = itemId,
            ["hold_date"] = holdDate,
            ["priority"] = priority,
            ["status"] = status,
            ["expiration_date"] = expirationDate,
            ["waiting_date"] = status == "W" ? "2026-12-11" : null,
            ["pickup_library_id"] = "TEST",
            ["item_level"] = false,
            ["suspended"] = false,
            ["timestamp"] = "2026-12-11T08:00:00+08:00",
        };

    /// <summary>
    /// An item whose own "not for loan" status is 0. <paramref name="effectiveNotForLoan"/> is therefore what its item
    /// type gives, as Koha sends it (brief 023, rule 3).
    /// </summary>
    public static JsonObject Item(int itemId, int lost = 0, int withdrawn = 0, int effectiveNotForLoan = 0, string? checkedOutDate = null) =>
        new()
        {
            ["item_id"] = itemId,
            ["biblio_id"] = 977,
            ["external_id"] = $"MO-{itemId}",
            ["lost_status"] = lost,
            ["withdrawn"] = withdrawn,
            ["not_for_loan_status"] = 0,
            ["effective_not_for_loan_status"] = effectiveNotForLoan,
            ["checked_out_date"] = checkedOutDate,
            ["damaged_status"] = 0,
            ["home_library_id"] = "TEST",
            ["biblio"] = new JsonObject { ["biblio_id"] = 977, ["title"] = "The Little Prince", ["author"] = "Saint-Exupéry" },
        };

    public static HttpResponseMessage Array(params JsonObject[] entries) =>
        KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. entries]).ToJsonString());

    public static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    public static PatronId Patron(int value) =>
        PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    public static TitleId Title(int value) =>
        TitleId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    public static ReservationId Reservation(int value) =>
        ReservationId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
