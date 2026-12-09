using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Members.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Returns.Adapters;

/// <summary>
/// Returns a book in Koha with one <c>addCheckin</c> request, which is sent exactly once (brief 008, part 3, rule 2;
/// EX-010), and translates Koha's answer into an outcome in <see cref="Translate"/> (rule 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for three reasons. The generated <c>addCheckin</c>
/// cannot send <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes. The generated <c>Checkin</c> types the
/// embedded objects as untyped. And the generated body would send every property with its default value, where rule 2
/// allows only <c>external_id</c>. The path, the method, the header, and the fields come from <c>addCheckin</c> in
/// <c>contracts/checkins.openapi.json</c> (EX-001). A log line may hold the barcode, and never a patron's name or card
/// number (part 3, "Patron data").
/// </remarks>
internal sealed partial class KohaReturnBookAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaReturnBookAdapter> logger) : IReturnBookGateway
{
    private const string Embed = "checkout.patron,item.biblio,hold.patron";
    private const string NotIssued = "not_issued";
    private const string HoldFound = "hold_found";
    private const string HoldAutoFilled = "hold_auto_filled";
    private const string HoldAutoFillFailed = "hold_auto_fill_failed";

    public async Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(barcode);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var body = new JsonObject { ["external_id"] = barcode.Value };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, "checkins"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, Embed);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return Translate(status, answer, barcode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// The table of rule 3. A 200 with a positive <c>checkout_id</c>, a <c>checkout</c>, and an <c>item</c> is the
    /// return. A 412 <c>confirmation_required</c> whose <c>confirms</c> holds only <c>not_issued</c> is "not on loan",
    /// and one with any other key is a refusal, as is a 403 <c>checkin_blocked</c>. A 404 <c>not_found</c> is "book not
    /// found". Every other answer is a failure of brief 001.
    /// </summary>
    private ReturnBookGatewayResult Translate(int status, JsonDocument? answer, Barcode barcode)
    {
        var root = answer?.RootElement is { ValueKind: JsonValueKind.Object } element ? ReadableJson.Properties(element) : null;
        var errorCode = root is null ? null : ReadableJson.Text(root, "error_code");
        switch (status)
        {
            case 200:
                return root is not null && ReadReturn(root) is { } book
                    ? ReturnBookGatewayResult.Returned(book)
                    : ReturnedWithoutUsableAnswer(barcode);
            case 412 when errorCode == "confirmation_required" && Keys(root!, "confirms") is { Count: > 0 } confirms:
                if (confirms is [NotIssued])
                {
                    return ReturnBookGatewayResult.Failed(ReturnBookOutcome.NotOnLoan);
                }

                return Refused(barcode, status, errorCode, confirms);
            case 403 when errorCode == "checkin_blocked":
                return Refused(barcode, status, errorCode, Keys(root!, "blockers") ?? []);
            case 404 when errorCode == "not_found":
                return ReturnBookGatewayResult.Failed(ReturnBookOutcome.BookNotFound);
            default:
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
        }
    }

    /// <summary>
    /// The return from Koha's 200, or <c>null</c> when the answer lacks what rule 3 requires: a positive
    /// <c>checkout_id</c>, the embedded <c>checkout</c> with its <c>checkin_date</c> and <c>due_date</c>, and the
    /// embedded <c>item</c> with its barcode and the number of its title.
    /// </summary>
    private static ReturnedBook? ReadReturn(IReadOnlyDictionary<string, JsonElement> root)
    {
        if (!root.TryGetValue("checkout_id", out var checkoutId)
            || checkoutId.ValueKind != JsonValueKind.Number
            || !checkoutId.TryGetInt32(out var checkoutNumber)
            || checkoutNumber <= 0
            || KohaReturnJson.Object(root, "checkout") is not { } checkout
            || !root.TryGetValue("item", out var embeddedItem)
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
            ReadReservation(root));
    }

    /// <summary>
    /// The reservation of rule 4, read from Koha's <c>messages</c>. <c>hold_auto_filled</c>, or <c>hold_found</c> with
    /// the payload <c>status</c> <c>waiting</c>, means that Koha set the book aside for the reader of the embedded
    /// <c>hold.patron</c>; this is checked first, because Koha sends <c>hold_found</c> with the status
    /// <c>reserved</c> before <c>hold_auto_filled</c> (test Koha, 26.11, 2026-12-09). Otherwise <c>hold_found</c> or
    /// <c>hold_auto_fill_failed</c> means that Koha did not set it aside. Every other message is ignored.
    /// </summary>
    private static FoundReservation? ReadReservation(IReadOnlyDictionary<string, JsonElement> root)
    {
        var messages = Messages(root);
        if (messages.Any(message => message.Name == HoldAutoFilled
            || (message.Name == HoldFound && message.Payload is { } payload && ReadableJson.Text(payload, "status") == "waiting")))
        {
            var hold = KohaReturnJson.Object(root, "hold");
            return FoundReservation.SetAsideFor(hold is null ? null : KohaReturnJson.ReadPatron(hold, "patron"));
        }

        var unfilled = messages.Where(message => message.Name is HoldFound or HoldAutoFillFailed).ToList();
        return unfilled.Count == 0 ? null : FoundReservation.NotSetAside(string.Join("; ", unfilled.Select(Cause)));
    }

    /// <summary>
    /// Koha's message for the log: its name, with the payload's <c>status</c> and <c>error_code</c> when they look
    /// like Koha's codes. The payload's other values, such as the reader's number, are left out.
    /// </summary>
    private static string Cause(KohaMessage message)
    {
        var cause = new StringBuilder(message.Name);
        foreach (var name in (string[])["status", "error_code"])
        {
            if (message.Payload is { } payload && KohaErrorCodeLogFilter.Filter(ReadableJson.Text(payload, name)) is { } value)
            {
                cause.Append(' ').Append(name).Append(' ').Append(value);
            }
        }

        return cause.ToString();
    }

    /// <summary>The entries of <c>messages</c> whose <c>message</c> is text; a missing or unreadable list is empty.</summary>
    private static List<KohaMessage> Messages(IReadOnlyDictionary<string, JsonElement> root)
    {
        if (!root.TryGetValue("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<KohaMessage>();
        foreach (var entry in messages.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object)
            {
                var properties = ReadableJson.Properties(entry);
                if (ReadableJson.Text(properties, "message") is { } name)
                {
                    result.Add(new KohaMessage(name, KohaReturnJson.Object(properties, "payload")));
                }
            }
        }

        return result;
    }

    /// <summary>The keys of the named object, sorted, or <c>null</c> when it is not an object.</summary>
    private static List<string>? Keys(IReadOnlyDictionary<string, JsonElement> root, string name) =>
        KohaReturnJson.Object(root, name) is { } value ? [.. value.Keys.Order(StringComparer.Ordinal)] : null;

    private ReturnBookGatewayResult Refused(Barcode barcode, int status, string? errorCode, IReadOnlyList<string> keys)
    {
        LogRefused(barcode.Value, status, errorCode, string.Join(", ", keys.Select(KohaErrorCodeLogFilter.Filter).OfType<string>()));
        return ReturnBookGatewayResult.Failed(ReturnBookOutcome.Refused);
    }

    private ReturnBookGatewayResult ReturnedWithoutUsableAnswer(Barcode barcode)
    {
        LogReturnedWithoutUsableAnswer(barcode.Value);
        return Failed(KohaFailure.InvalidResponse, statusCode: 200);
    }

    private ReturnBookGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ReturnBookGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => ReturnBookOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => ReturnBookOutcome.Unavailable,
            _ => ReturnBookOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha addCheckin failed in returns.return: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addCheckin refused the return of barcode {Barcode} in returns.return: Koha status {KohaStatus}, " +
            "error code {KohaErrorCode}, reasons {KohaReasons}.")]
    private partial void LogRefused(string barcode, int kohaStatus, string? kohaErrorCode, string kohaReasons);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addCheckin answered 200 for barcode {Barcode} in returns.return, but the answer holds no usable " +
            "return. The book may be returned.")]
    private partial void LogReturnedWithoutUsableAnswer(string barcode);

    /// <summary>One entry of Koha's <c>messages</c>: its name and its payload, when the payload is an object.</summary>
    private sealed record KohaMessage(string Name, IReadOnlyDictionary<string, JsonElement>? Payload);
}
