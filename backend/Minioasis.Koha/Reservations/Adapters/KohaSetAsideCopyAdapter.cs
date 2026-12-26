using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Returns.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// The Koha requests of Set aside (brief 023, part 3, rule 11): <c>listItems</c> finds the copy by its exact barcode,
/// and <c>addCheckin</c> with the confirmation for a copy that is not on loan makes the one write, which is sent one
/// time and never repeated (part 5; EX-010). Koha's answers are translated here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, because a generated <c>listItems</c> cannot send
/// <c>x-koha-embed</c> or read the item as rule 10 needs it, and <c>contracts/checkins.openapi.json</c> has no generated
/// client. The paths, methods, headers, and fields come from <c>listItems</c> in <c>contracts/items.openapi.json</c> and
/// from <c>addCheckin</c> in <c>contracts/checkins.openapi.json</c> (EX-001). A log line may hold the barcode, and never
/// a patron's number, name, or card number, nor Koha's answer (part 3, "Patron data").
/// </remarks>
internal sealed class KohaSetAsideCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSetAsideCopyAdapter> logger) : ISetAsideCopyGateway
{
    private const string ListItems = "listItems in reservations.set_aside";
    private const string AddCheckin = "addCheckin in reservations.set_aside";
    private const string HoldFound = "hold_found";
    private const string HoldAutoFilled = "hold_auto_filled";
    private const string HoldAutoFillFailed = "hold_auto_fill_failed";

    /// <summary>
    /// <c>GET /items?external_id={barcode}&amp;_match=exact</c>, as brief 007, rule 3, finds a copy. Without
    /// <c>_match=exact</c>, Koha would match any part of a barcode. No item is <c>null</c>. A status other than 200, more
    /// than one item, or an item without a positive <c>biblio_id</c> or the values of rule 10 is a failure of Koha.
    /// </summary>
    public async Task<CopyOfTitle?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"items?external_id={Uri.EscapeDataString(barcode.Value)}&_match=exact"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, ListItems, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            throw KohaFailures.InvalidAnswer(logger, ListItems, status);
        }

        return items.GetArrayLength() switch
        {
            0 => null,
            1 when KohaTitleShelfAdapter.ReadCopy(items[0]) is { } copy
                && KohaHoldJson.PositiveNumber(items[0], "biblio_id") is { } number
                && TitleId.TryCreate(number, out var titleId) => new CopyOfTitle(titleId, copy),
            _ => throw KohaFailures.InvalidAnswer(logger, ListItems, status),
        };
    }

    /// <summary>
    /// <c>POST /checkins</c> with only <c>external_id</c>, <c>x-koha-embed: hold.patron</c>, and
    /// <c>x-koha-override: not_issued</c>. For a 200, Koha's <c>messages</c> alone decide: <c>hold_auto_filled</c>, or
    /// <c>hold_found</c> with the payload <c>status</c> <c>waiting</c>, means that Koha set the copy aside for the
    /// embedded <c>hold.patron</c>; this is checked first, because Koha sends <c>hold_found</c> with the status
    /// <c>reserved</c> before <c>hold_auto_filled</c> (test Koha, 26.11, 2026-12-26). Otherwise <c>hold_found</c> or
    /// <c>hold_auto_fill_failed</c> means that Koha did not set it aside, which is a failure of Koha whose cause is
    /// logged under the request's trace identifier. With none of these, the reservation ended before the check-in. A
    /// 412, and a 403 <c>checkin_blocked</c>, are a refused check-in. Every other answer is a failure of brief 001.
    /// </summary>
    public async Task<SetAsideCopyGatewayResult> SetAsideAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["external_id"] = barcode.Value };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, "checkins"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "hold.patron");
        request.Headers.Add("x-koha-override", "not_issued");

        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        var root = answer?.RootElement is { ValueKind: JsonValueKind.Object } value ? value : (JsonElement?)null;
        switch (status)
        {
            case 200 when root is { } checkin:
                return ReadSetAside(barcode, checkin);
            case 200:
                logger.LogWarning(
                    "Koha addCheckin answered 200 for barcode {Barcode} in reservations.set_aside, but the answer is not an " +
                        "object. The copy may be set aside.",
                    barcode.Value);
                throw KohaFailures.InvalidAnswer(logger, AddCheckin, 200);
            case 412:
            case 403 when root is { } refusal && Text(refusal, "error_code") == "checkin_blocked":
                logger.LogWarning(
                    "Koha addCheckin refused the check-in of barcode {Barcode} in reservations.set_aside with status {KohaStatus}.",
                    barcode.Value,
                    status);
                return SetAsideCopyGatewayResult.NotSetAside;
            default:
                throw KohaFailures.Status(logger, AddCheckin, status);
        }
    }

    private HttpClient Client => httpClientFactory.CreateClient(KohaClientNames.Api);

    private SetAsideCopyGatewayResult ReadSetAside(Barcode barcode, JsonElement checkin)
    {
        // The entries of messages whose message is text; a missing list is empty.
        var messages = new List<(string Name, JsonElement? Payload)>();
        if (checkin.TryGetProperty("messages", out var entries) && entries.ValueKind == JsonValueKind.Array)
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
            return SetAsideCopyGatewayResult.SetAsideFor(
                KohaReturnJson.Object(checkin, "hold") is { } hold ? KohaReturnJson.ReadPatron(hold, "patron") : null);
        }

        // The cause is each message's name, with the payload's status and error_code when they look like Koha's codes.
        // The payload's other values, such as the patron's number, are left out.
        var causes = messages
            .Where(message => message.Name is HoldFound or HoldAutoFillFailed)
            .Select(message =>
            {
                var cause = new StringBuilder(message.Name);
                foreach (var name in (string[])["status", "error_code"])
                {
                    if (message.Payload is { } payload && KohaErrorCodeLogFilter.Filter(Text(payload, name)) is { } code)
                    {
                        cause.Append(' ').Append(name).Append(' ').Append(code);
                    }
                }

                return cause.ToString();
            })
            .ToList();
        if (causes.Count > 0)
        {
            throw KohaFailures.Logged(logger, new KohaFailedException(
                KohaErrorDefinitions.InvalidResponse,
                $"Koha {AddCheckin} checked in the copy and did not set it aside: {string.Join("; ", causes)}."));
        }

        logger.LogWarning(
            "Koha addCheckin checked in barcode {Barcode} in reservations.set_aside and found no reservation to fill. The " +
                "check-in of a copy that is not on loan is recorded.",
            barcode.Value);
        return SetAsideCopyGatewayResult.NotSetAside;
    }

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
