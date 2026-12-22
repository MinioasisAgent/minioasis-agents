using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Loans.TestDoubles;

/// <summary>
/// Koha's answers to the requests of the loan capability, shaped as the test Koha (26.11) sends them, and a stub
/// transport that answers each of the four requests by its path.
/// </summary>
internal static class KohaLoans
{
    /// <summary>A name that a log line cannot hold by chance: Koha's availability answer names the other borrower.</summary>
    public const string OtherBorrowerName = "Zhi Hao Lim-Distinctive";

    public static PatronId Patron(int value) =>
        PatronId.TryCreate(value, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(value));

    public static Barcode Barcode(string text) =>
        Application.Loans.Models.Barcode.TryCreate(text, out var barcode) ? barcode : throw new ArgumentOutOfRangeException(nameof(text));

    /// <summary>An item of <c>listItems</c> with its bibliographic record embedded.</summary>
    public static JsonObject Item(int itemId = 232, int biblioId = 233, string? barcode = "MO-0001", string? title = "The Little Prince") =>
        new()
        {
            ["item_id"] = itemId,
            ["biblio_id"] = biblioId,
            ["external_id"] = barcode,
            ["callnumber"] = "QA 76",
            ["home_library_id"] = "TEST",
            ["biblio"] = new JsonObject
            {
                ["biblio_id"] = biblioId,
                ["title"] = title,
                ["author"] = "Antoine de Saint-Exupéry",
            },
        };

    public static HttpResponseMessage Items(params JsonObject[] items) =>
        KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. items]).ToJsonString());

    /// <summary>An availability answer with these blockers, confirmations, and warnings.</summary>
    public static HttpResponseMessage Availability(
        JsonObject? blockers = null,
        JsonObject? confirms = null,
        JsonObject? warnings = null) =>
        KohaResponses.Json(
            HttpStatusCode.OK,
            new JsonObject
            {
                ["blockers"] = blockers ?? new JsonObject(),
                ["confirms"] = confirms ?? new JsonObject(),
                ["warnings"] = warnings ?? new JsonObject(),
                ["confirmation_token"] = confirms is null || confirms.Count == 0 ? null : "eyJhbGciOiJIUzI1NiJ9.x.y",
            }.ToJsonString());

    /// <summary>A checkout as Koha's <c>addCheckout</c> answers it.</summary>
    public static JsonObject Checkout(
        int itemId = 232,
        int patronId = 42,
        string checkoutDate = "2026-12-09T00:21:46+08:00",
        string dueDate = "2026-12-23T23:59:00+08:00") =>
        new()
        {
            ["checkout_id"] = 77,
            ["item_id"] = itemId,
            ["patron_id"] = patronId,
            ["library_id"] = "TEST",
            ["checkout_date"] = checkoutDate,
            ["due_date"] = dueDate,
            ["checkin_date"] = null,
            ["renewals_count"] = 0,
            ["auto_renew"] = false,
            ["onsite_checkout"] = false,
            ["timestamp"] = checkoutDate,
        };

    public static HttpResponseMessage Created(JsonObject checkout) =>
        KohaResponses.Json(HttpStatusCode.Created, checkout.ToJsonString());

    public static HttpResponseMessage Error(HttpStatusCode status, string error) =>
        KohaResponses.Json(status, JsonSerializer.Serialize(new
        {
            error
        }));

    /// <summary>
    /// A transport that answers <c>listItems</c>, <c>availabilityCheckouts</c>, <c>addCheckout</c>, and
    /// <c>editHold</c> each with its own answer, and fails the test on any other request. By default, <c>editHold</c>
    /// answers 200 with the reservation.
    /// </summary>
    public static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> CheckingOut(
        Func<HttpResponseMessage>? items = null,
        Func<HttpResponseMessage>? availability = null,
        Func<HttpResponseMessage>? checkout = null,
        Func<HttpResponseMessage>? editHold = null) =>
        (request, _) => Task.FromResult((request.Method.Method, request.RequestUri!.AbsolutePath) switch
        {
            ("GET", "/api/v1/items") => (items ?? (() => Items(Item())))(),
            ("GET", "/api/v1/checkouts/availability") => (availability ?? (() => Availability()))(),
            ("POST", "/api/v1/checkouts") => (checkout ?? (() => Created(Checkout())))(),
            ("PATCH", var path) when path.StartsWith("/api/v1/holds/", StringComparison.Ordinal) =>
                (editHold ?? (() => KohaResponses.Json(HttpStatusCode.OK, """{"hold_id":7,"priority":1,"status":null,"item_id":null}""")))(),
            _ => throw new InvalidOperationException($"Unexpected request {request.Method} {request.RequestUri}."),
        });

    /// <summary>
    /// An availability answer of the test Koha (26.11, 2026-12-22) for a copy reserved for another patron:
    /// <paramref name="code"/>, <c>RESERVED</c> or <c>RESERVE_WAITING</c>, with that patron's data and the
    /// reservation's <c>reserve_id</c> among the confirmations, and a confirmation token.
    /// </summary>
    public static HttpResponseMessage ReservedAvailability(
        string code,
        JsonNode? reserveId = null,
        JsonObject? blockers = null,
        string? token = ReservationToken) =>
        KohaResponses.Json(
            HttpStatusCode.OK,
            new JsonObject
            {
                ["blockers"] = blockers ?? new JsonObject(),
                ["confirms"] = new JsonObject
                {
                    [code] = 1,
                    ["resfirstname"] = OtherBorrowerName,
                    ["ressurname"] = "Reserver",
                    ["rescardnumber"] = "556677",
                    ["resborrowernumber"] = 3001,
                    ["resbranchcode"] = "TEST",
                    ["reserve_id"] = reserveId ?? JsonValue.Create(7),
                },
                ["warnings"] = new JsonObject(),
                ["confirmation_token"] = token,
            }.ToJsonString());

    /// <summary>A confirmation token as Koha writes it, with characters that a query must escape.</summary>
    public const string ReservationToken = "eyJhbGciOiJIUzI1NiJ9.eyJpZCI6IjE6MjMyOlJFU0VSVkVEIn0.a+b/c=";
}
