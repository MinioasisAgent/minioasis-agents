using Minioasis.Application.Loans.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Returns.TestDoubles;

/// <summary>
/// Koha's answers to the requests of the return capability, shaped as the test Koha (26.11, 2026-12-09) sends them.
/// </summary>
internal static class KohaReturns
{
    /// <summary>A patron's name that a log line cannot hold by chance.</summary>
    public const string PatronFirstName = "Mei Ling-Distinctive";

    /// <summary>A card number that a log line cannot hold by chance.</summary>
    public const string PatronCardNumber = "CARD-4417-DISTINCT";

    public static Barcode Barcode(string text) =>
        Application.Loans.Models.Barcode.TryCreate(text, out var barcode) ? barcode : throw new ArgumentOutOfRangeException(nameof(text));

    public static JsonObject Patron(int patronId = 42, string? cardNumber = PatronCardNumber, string? firstName = PatronFirstName, string? surname = "Tan") =>
        new()
        {
            ["patron_id"] = patronId,
            ["cardnumber"] = cardNumber,
            ["firstname"] = firstName,
            ["surname"] = surname,
            ["category_id"] = "FREE",
            ["library_id"] = "TEST",
        };

    public static JsonObject Item(int itemId = 232, int biblioId = 233, string? barcode = "MO-0001", string? title = "The Little Prince") =>
        new()
        {
            ["item_id"] = itemId,
            ["biblio_id"] = biblioId,
            ["external_id"] = barcode,
            ["biblio"] = new JsonObject { ["biblio_id"] = biblioId, ["title"] = title },
        };

    /// <summary>A returned checkout, with the patron embedded unless <paramref name="patron"/> is <c>null</c>.</summary>
    public static JsonObject Checkout(
        JsonObject? patron,
        string checkinDate = "2026-12-09T16:52:11+08:00",
        string dueDate = "2026-12-23T23:59:00+08:00") =>
        new()
        {
            ["checkout_id"] = 48,
            ["item_id"] = 232,
            ["patron_id"] = patron?["patron_id"]?.GetValue<int>(),
            ["checkout_date"] = "2026-12-09T16:52:10+08:00",
            ["checkin_date"] = checkinDate,
            ["due_date"] = dueDate,
            ["patron"] = patron,
        };

    public static JsonObject Message(string message, JsonObject? payload = null)
    {
        var entry = new JsonObject { ["message"] = message, ["type"] = "info" };
        if (payload is not null)
        {
            entry["payload"] = payload;
        }

        return entry;
    }

    /// <summary>Koha's 200 to <c>addCheckin</c>: the return of a book on loan, with these messages and this hold.</summary>
    public static JsonObject Checkin(JsonObject? hold = null, params JsonObject[] messages) =>
        new()
        {
            ["checkin_id"] = 48,
            ["checkout_id"] = 48,
            ["item_id"] = 232,
            ["hold_id"] = hold?["hold_id"]?.GetValue<int>(),
            ["checkout"] = Checkout(Patron()),
            ["item"] = Item(),
            ["hold"] = hold,
            ["messages"] = new JsonArray([Message("was_returned"), .. messages]),
        };

    public static JsonObject Hold(JsonObject? patron) =>
        new()
        {
            ["hold_id"] = 3,
            ["patron_id"] = patron?["patron_id"]?.GetValue<int>(),
            ["status"] = "W",
            ["patron"] = patron
        };

    public static HttpResponseMessage Ok(JsonNode body) => KohaResponses.Json(HttpStatusCode.OK, body.ToJsonString());

    /// <summary>Koha's 412 to <c>addCheckin</c>, with these keys in <c>confirms</c>.</summary>
    public static HttpResponseMessage ConfirmationRequired(params string[] confirms)
    {
        var keys = new JsonObject();
        foreach (var key in confirms)
        {
            keys[key] = "MO-0001";
        }

        return KohaResponses.Json(
            HttpStatusCode.PreconditionFailed,
            new JsonObject
            {
                ["error"] = "Confirmation required",
                ["error_code"] = "confirmation_required",
                ["blockers"] = new JsonObject(),
                ["confirms"] = keys,
                ["confirmation_token"] = "eyJhbGciOiJIUzI1NiJ9.x.y",
                ["item"] = Item(),
            }.ToJsonString());
    }
}
