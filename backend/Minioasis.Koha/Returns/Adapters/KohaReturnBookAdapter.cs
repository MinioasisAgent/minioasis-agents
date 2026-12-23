using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Returns.Adapters;

/// <summary>
/// Returns a book in Koha with one <c>addCheckin</c> request, which is sent exactly once (brief 008, part 3, rule 2;
/// EX-010), and translates Koha's answer (rule 3; ER-010). For a return with "Damaged" ticked, it also finds the copy
/// with <c>listItems</c> and marks it damaged with <c>updateBiblioItem</c> (brief 044, part 3).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, for three reasons. A generated <c>addCheckin</c>
/// could not send <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes. A generated <c>Checkin</c> would type
/// the embedded objects as untyped. And a generated body would send every property with its default value, where rule 2
/// allows only <c>external_id</c>. The path, the method, the header, and the fields come from <c>addCheckin</c> in
/// <c>contracts/checkins.openapi.json</c> (EX-001). A log line may hold the barcode, and never a patron's name or card
/// number (part 3, "Patron data"). The write of the damaged mark is built here too, because a generated
/// <c>updateBiblioItem</c> would send every property of its item type, where brief 044 allows only
/// <c>damaged_status</c>.
/// </remarks>
internal sealed class KohaReturnBookAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaReturnBookAdapter> logger) : IReturnBookGateway
{
    private const string Operation = "addCheckin in returns.return";
    private const string FindOperation = "listItems in returns.return";
    private const string Embed = "checkout.patron,item.biblio,hold.patron";
    private const string NotIssued = "not_issued";
    private const string BlockedWithdrawn = "blocked_withdrawn";
    private const string HoldFound = "hold_found";
    private const string HoldAutoFilled = "hold_auto_filled";
    private const string HoldAutoFillFailed = "hold_auto_fill_failed";

    /// <summary>
    /// The table of rule 3. A 200 with a positive <c>checkout_id</c>, a <c>checkout</c>, and an <c>item</c> is the
    /// return. A 412 <c>confirmation_required</c> whose <c>confirms</c> holds only <c>not_issued</c> is "not on loan",
    /// and one with any other key is a refusal. A 403 <c>checkin_blocked</c> whose <c>blockers</c> hold
    /// <c>blocked_withdrawn</c> is "withdrawn" (brief 055, rule 5), and any other <c>checkin_blocked</c> is a refusal. A
    /// 404 <c>not_found</c> is "book not found". Every other answer is a failure of brief 001.
    /// </summary>
    public async Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var body = new JsonObject { ["external_id"] = barcode.Value };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, "checkins"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, Embed);

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);

        var isObject = answer?.RootElement.ValueKind == JsonValueKind.Object;
        var root = isObject ? answer!.RootElement : default;
        var errorCode = isObject ? Text(root, "error_code") : null;
        switch (status)
        {
            case 200:
                if (isObject && ReadReturn(root) is { } book)
                {
                    return ReturnBookGatewayResult.Returned(book);
                }

                logger.LogWarning(
                    "Koha addCheckin answered 200 for barcode {Barcode} in returns.return, but the answer holds no usable " +
                        "return. The book may be returned.",
                    barcode.Value);
                throw KohaFailures.InvalidAnswer(logger, Operation, 200);
            case 412 when errorCode == "confirmation_required" && Keys(root, "confirms") is { Count: > 0 } confirms:
                if (confirms is [NotIssued])
                {
                    return ReturnBookGatewayResult.Failed(ReturnBookOutcome.NotOnLoan);
                }

                return Refused(barcode, status, errorCode, confirms);
            case 403 when errorCode == "checkin_blocked":
                var blockers = Keys(root, "blockers") ?? [];
                return blockers.Contains(BlockedWithdrawn)
                    ? ReturnBookGatewayResult.Failed(ReturnBookOutcome.Withdrawn)
                    : Refused(barcode, status, errorCode, blockers);
            case 404 when errorCode == "not_found":
                return ReturnBookGatewayResult.Failed(ReturnBookOutcome.BookNotFound);
            default:
                throw KohaFailures.Status(logger, Operation, status);
        }
    }

    /// <summary>
    /// Finds the copy by its exact barcode, as checking out a book does. The copy's title number comes from the embedded
    /// <c>biblio</c>, so an item without it cannot be used. No log line holds the barcode.
    /// </summary>
    public async Task<CopyToReturn?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        var item = await KohaItemByBarcode.FindAsync(
            httpClientFactory.CreateClient(KohaClientNames.Api),
            options.Value.ApiBaseAddress,
            barcode,
            logger,
            FindOperation,
            cancellationToken);
        if (item is null)
        {
            return null;
        }

        return item.BibliographicRecordId is { } biblioId && TitleId.TryCreate(biblioId, out var titleId)
            ? new CopyToReturn(titleId, item.ItemId, item.OnLoan, item.Damaged)
            : throw KohaFailures.InvalidAnswer(logger, FindOperation, 200);
    }

    /// <summary>
    /// Sends only <c>damaged_status</c> 1, one time and never again (brief 044, rule 3; EX-010). Koha then sets
    /// <c>damaged_date</c> and keeps every other value of the item (test Koha, 26.11, 2026-12-19; brief 044, decision
    /// 1). Any answer other than 200 is a failure.
    /// </summary>
    public async Task MarkCopyDamagedAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["damaged_status"] = 1 };
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items/{itemId.Value}");
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, $"updateBiblioItem in returns.return for title {titleId}, copy {itemId}", status);
        }
    }

    /// <summary>
    /// The return from Koha's 200, or <c>null</c> when the answer lacks what rule 3 requires: a positive
    /// <c>checkout_id</c>, the embedded <c>checkout</c> with its <c>checkin_date</c> and <c>due_date</c>, and the
    /// embedded <c>item</c> with its barcode and the number of its title.
    /// </summary>
    private static ReturnedBook? ReadReturn(JsonElement root)
    {
        if (!root.TryGetProperty("checkout_id", out var checkoutId)
            || checkoutId.ValueKind != JsonValueKind.Number
            || !checkoutId.TryGetInt32(out var checkoutNumber)
            || checkoutNumber <= 0
            || KohaReturnJson.Object(root, "checkout") is not { } checkout
            || !root.TryGetProperty("item", out var embeddedItem)
            || KohaLoanJson.ReadItem(embeddedItem) is not { BibliographicRecordId: { } biblioId, Barcode: { } itemBarcode } item
            || KohaLoanJson.DateTime(checkout, "checkin_date") is not { } returnedAt
            || KohaLoanJson.DateTime(checkout, "due_date") is not { } dueAt)
        {
            return null;
        }

        return new ReturnedBook(
            biblioId,
            itemBarcode,
            item.Title,
            returnedAt,
            dueAt,
            KohaReturnJson.ReadPatron(checkout, "patron"),
            ReadReservation(root),
            item.Damaged);
    }

    /// <summary>
    /// The reservation of rule 4, read from Koha's <c>messages</c>. <c>hold_auto_filled</c>, or <c>hold_found</c> with
    /// the payload <c>status</c> <c>waiting</c>, means that Koha set the book aside for the reader of the embedded
    /// <c>hold.patron</c>; this is checked first, because Koha sends <c>hold_found</c> with the status
    /// <c>reserved</c> before <c>hold_auto_filled</c> (test Koha, 26.11, 2026-12-09). Otherwise <c>hold_found</c> or
    /// <c>hold_auto_fill_failed</c> means that Koha did not set it aside. Every other message is ignored.
    /// </summary>
    private static FoundReservation? ReadReservation(JsonElement root)
    {
        // The entries of messages whose message is text; a missing list is empty.
        var messages = new List<(string Name, JsonElement? Payload)>();
        if (root.TryGetProperty("messages", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in entries.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object && Text(entry, "message") is { } name)
                {
                    messages.Add((name, KohaReturnJson.Object(entry, "payload")));
                }
            }
        }

        if (messages.Any(message => message.Name == HoldAutoFilled
            || (message.Name == HoldFound && message.Payload is { } payload && Text(payload, "status") == "waiting")))
        {
            return FoundReservation.SetAsideFor(
                KohaReturnJson.Object(root, "hold") is { } hold ? KohaReturnJson.ReadPatron(hold, "patron") : null);
        }

        // The cause for the log is each message's name, with the payload's status and error_code when they look like
        // Koha's codes. The payload's other values, such as the reader's number, are left out.
        var causes = messages
            .Where(message => message.Name is HoldFound or HoldAutoFillFailed)
            .Select(message =>
            {
                var cause = new StringBuilder(message.Name);
                foreach (var name in (string[])["status", "error_code"])
                {
                    if (message.Payload is { } payload && KohaErrorCodeLogFilter.Filter(Text(payload, name)) is { } value)
                    {
                        cause.Append(' ').Append(name).Append(' ').Append(value);
                    }
                }

                return cause.ToString();
            })
            .ToList();
        return causes.Count == 0 ? null : FoundReservation.NotSetAside(string.Join("; ", causes));
    }

    /// <summary>The keys of the named object, sorted, or <c>null</c> when it is not an object.</summary>
    private static List<string>? Keys(JsonElement root, string name) =>
        KohaReturnJson.Object(root, name) is { } value ? [.. value.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)] : null;

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private ReturnBookGatewayResult Refused(Barcode barcode, int status, string? errorCode, IReadOnlyList<string> keys)
    {
        logger.LogWarning(
            "Koha addCheckin refused the return of barcode {Barcode} in returns.return: Koha status {KohaStatus}, " +
                "error code {KohaErrorCode}, reasons {KohaReasons}.",
            barcode.Value,
            status,
            errorCode,
            string.Join(", ", keys.Select(KohaErrorCodeLogFilter.Filter).OfType<string>()));
        return ReturnBookGatewayResult.Failed(ReturnBookOutcome.Refused);
    }
}
