using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Authentication.Exceptions;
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

namespace Minioasis.Koha.Memberships.Adapters;

/// <summary>
/// Reads a patron's membership from Koha and makes the writes of brief 029 (rules 5, 7, and 9) and the deletion of the
/// attribute <c>TERMINATED</c> of brief 030 (rule 8), and translates Koha's
/// answers into outcomes (ER-010). Each write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client, as in the neighbouring adapters, so that each body
/// holds exactly the properties that the brief names. The paths, methods, and bodies come from <c>getPatron</c>,
/// <c>updatePatron</c>, <c>addPatronDebit</c>, <c>addPatronCredit</c>, <c>addPatronAttribute</c>, and
/// <c>deletePatronAttribute</c> in <c>contracts/patrons.openapi.json</c> (EX-001). The change of the patron
/// sends only the surname, the library, and the category, which Koha requires, and the dates that change: Koha 26.11
/// keeps every property that a <c>PUT</c> leaves out, the extended attributes included (test Koha, 2026-12-13). No log
/// line holds a value of the patron's record.
/// </remarks>
internal sealed partial class KohaMembershipAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaMembershipAdapter> logger) : IMembershipGateway
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string NotFound = "not_found";

    public async Task<MembershipGatewayResult<StoredMembership>> ReadMembershipAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        using var exchange = await SendAsync(HttpMethod.Get, $"patrons/{patronId}", body: null, cancellationToken, embedAttributes: true);
        switch (exchange.Status)
        {
            case 200:
                return ReadMembership(exchange.Answer, patronId) is { } membership
                    ? MembershipGatewayResult<StoredMembership>.Done(membership)
                    : MembershipGatewayResult<StoredMembership>.Failed(Failed("getPatron", patronId, KohaFailure.InvalidResponse, exchange.Status));
            case 404 when ErrorCode(exchange.Answer) == NotFound:
                return MembershipGatewayResult<StoredMembership>.Failed(MembershipGatewayOutcome.NotFound);
            default:
                return MembershipGatewayResult<StoredMembership>.Failed(Failed("getPatron", patronId, exchange));
        }
    }

    public async Task<MembershipGatewayResult<ChargeId>> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var body = new JsonObject
        {
            ["amount"] = amount,
            ["type"] = kind switch
            {
                MembershipCharge.Upgrade => "UPGRADE",
                MembershipCharge.Renewal => "ACCOUNT_RENEW",
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No such kind of charge."),
            },
            ["library_id"] = options.Value.LibraryId,
        };
        using var exchange = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/account/debits", body, cancellationToken);
        if (exchange.Status != 201)
        {
            return MembershipGatewayResult<ChargeId>.Failed(Failed("addPatronDebit", patronId, exchange));
        }

        // Without its number, the payment could not be set against the charge.
        return KohaAccountLineId(exchange.Answer) is { } chargeId
            ? MembershipGatewayResult<ChargeId>.Done(chargeId)
            : MembershipGatewayResult<ChargeId>.Failed(Failed("addPatronDebit", patronId, KohaFailure.InvalidResponse, exchange.Status));
    }

    public async Task<MembershipGatewayOutcome> BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentException.ThrowIfNullOrEmpty(patronTypeId);

        var body = new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.NextType,
            ["value"] = KohaNextTypeValue.Format(patronTypeId, from),
        };
        using var exchange = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/extended_attributes", body, cancellationToken);
        return exchange.Status == 201 ? MembershipGatewayOutcome.Done : Failed("addPatronAttribute", patronId, exchange);
    }

    public async Task<MembershipGatewayOutcome> UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(update);

        var body = new JsonObject
        {
            ["surname"] = stored.Surname,
            ["library_id"] = stored.LibraryCode,
            ["category_id"] = update.CategoryCode,
        };
        if (update.ExpiryDate is { } expiryDate)
        {
            body["expiry_date"] = expiryDate.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        if (update.DateRenewed is { } dateRenewed)
        {
            body["date_renewed"] = dateRenewed.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        using var exchange = await SendAsync(HttpMethod.Put, $"patrons/{patronId}", body, cancellationToken);

        // Only the status counts: Koha has saved the change whatever its body holds.
        return exchange.Status is 200 or 204 ? MembershipGatewayOutcome.Done : Failed("updatePatron", patronId, exchange);
    }

    public async Task<MembershipGatewayOutcome> RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        using var exchange = await SendAsync(
            HttpMethod.Delete,
            $"patrons/{patronId}/extended_attributes/{attributeId.ToString(CultureInfo.InvariantCulture)}",
            body: null,
            cancellationToken);

        // Koha answers 404 not_found for an attribute that is already gone, for example after another read removed it.
        return exchange.Status == 204 || (exchange.Status == 404 && ErrorCode(exchange.Answer) == NotFound)
            ? MembershipGatewayOutcome.Done
            : Failed("deletePatronAttribute", patronId, exchange);
    }

    public async Task<MembershipGatewayOutcome> RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(chargeId);

        var body = new JsonObject
        {
            ["credit_type"] = "PAYMENT",
            ["amount"] = amount,
            ["account_lines_ids"] = new JsonArray(chargeId.Value),
            ["library_id"] = options.Value.LibraryId,
        };
        using var exchange = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/account/credits", body, cancellationToken);
        return exchange.Status == 201 ? MembershipGatewayOutcome.Done : Failed("addPatronCredit", patronId, exchange);
    }

    /// <summary>
    /// Sends one request and reads the answer as JSON. A failure to get a token, a lost connection, and the deadline
    /// become a failure without a status; a cancellation by the caller travels up (ER-009).
    /// </summary>
    private async Task<Exchange> SendAsync(
        HttpMethod method,
        string path,
        JsonObject? body,
        CancellationToken cancellationToken,
        bool embedAttributes = false)
    {
        using var request = new HttpRequestMessage(method, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (embedAttributes)
        {
            request.Headers.Add(KohaPatronJson.EmbedHeader, KohaPatronJson.ExtendedAttributes);
        }

        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            return new Exchange((int)response.StatusCode, await KohaJsonBody.ReadAsync(response, cancellationToken), Failure: null);
        }
        catch (KohaAuthenticationException)
        {
            return new Exchange(Status: null, Answer: null, KohaFailure.AuthenticationFailed);
        }
        catch (HttpRequestException)
        {
            return new Exchange(Status: null, Answer: null, KohaFailure.Unavailable);
        }
        catch (TimeoutException)
        {
            return new Exchange(Status: null, Answer: null, KohaFailure.Unavailable);
        }
    }

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, <c>surname</c> as a string or <c>null</c>, <c>expiry_date</c> as a date, and
    /// <c>extended_attributes</c> as an array, is the membership. An attribute <c>NEXT_TYPE</c> must have a positive
    /// <c>extended_attribute_id</c> and a value that <see cref="KohaNextTypeValue"/> can read, and an attribute
    /// <c>TERMINATED</c> a positive <c>extended_attribute_id</c>. Any other answer is an
    /// invalid response, and nothing is written.
    /// </summary>
    private static StoredMembership? ReadMembership(JsonDocument? answer, PatronId patronId)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } root)
        {
            return null;
        }

        var patron = ReadableJson.Properties(root);
        if (!patron.TryGetValue("patron_id", out var id)
            || id.ValueKind != JsonValueKind.Number
            || !id.TryGetInt32(out var number)
            || number != patronId.Value
            || ReadableJson.Text(patron, "category_id") is not { Length: > 0 } categoryCode
            || ReadableJson.Text(patron, "library_id") is not { Length: > 0 } libraryCode
            || !TryTextOrNull(patron, "surname", out var surname)
            || !DateOnly.TryParseExact(ReadableJson.Text(patron, "expiry_date"), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiryDate)
            || !TryBooking(patron, out var booking)
            || !TryTermination(patron, out var terminationId))
        {
            return null;
        }

        return new StoredMembership(surname, libraryCode, categoryCode, expiryDate, booking, terminationId);
    }

    /// <summary>The first attribute <c>NEXT_TYPE</c> as a booking, <c>null</c> when there is none, or false when it cannot be read.</summary>
    private static bool TryBooking(IReadOnlyDictionary<string, JsonElement> patron, out StoredBooking? booking)
    {
        booking = null;
        if (!patron.TryGetValue(KohaPatronJson.ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var element in attributes.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var attribute = ReadableJson.Properties(element);
            if (ReadableJson.Text(attribute, "type") != KohaPatronAttributeTypes.NextType)
            {
                continue;
            }

            if (!attribute.TryGetValue("extended_attribute_id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out var attributeId)
                || attributeId <= 0
                || !KohaNextTypeValue.TryParse(ReadableJson.Text(attribute, "value"), out var patronTypeId, out var from))
            {
                return false;
            }

            booking = new StoredBooking(attributeId, patronTypeId, from);
            return true;
        }

        return true;
    }

    /// <summary>
    /// The <c>extended_attribute_id</c> of the attribute <c>TERMINATED</c> (brief 030, rule 8), <c>null</c> when there is
    /// none, or false when it cannot be read. <see cref="TryBooking"/> has already checked that the array is there.
    /// </summary>
    private static bool TryTermination(IReadOnlyDictionary<string, JsonElement> patron, out int? terminationId)
    {
        terminationId = null;
        foreach (var element in patron[KohaPatronJson.ExtendedAttributes].EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var attribute = ReadableJson.Properties(element);
            if (ReadableJson.Text(attribute, "type") != KohaPatronAttributeTypes.Terminated)
            {
                continue;
            }

            if (!attribute.TryGetValue("extended_attribute_id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out var attributeId)
                || attributeId <= 0)
            {
                return false;
            }

            terminationId = attributeId;
            return true;
        }

        return true;
    }

    /// <summary>Whether the property is present and is <c>null</c> or a string that can be read.</summary>
    private static bool TryTextOrNull(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        value = ReadableJson.Text(element);
        return value is not null;
    }

    /// <summary>The <c>account_line_id</c> of a new debit, or <c>null</c> when it cannot be read.</summary>
    private static ChargeId? KohaAccountLineId(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Properties(root).TryGetValue("account_line_id", out var id)
        && id.ValueKind == JsonValueKind.Number
        && id.TryGetInt32(out var number)
        && ChargeId.TryCreate(number.ToString(CultureInfo.InvariantCulture), out var chargeId)
            ? chargeId
            : null;

    /// <summary>The <c>error_code</c> of an error answer, or <c>null</c> when it has none that can be read.</summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            ? ReadableJson.Text(ReadableJson.Properties(root), "error_code")
            : null;

    private MembershipGatewayOutcome Failed(string operation, PatronId patronId, Exchange exchange) =>
        Failed(operation, patronId, exchange.Failure ?? KohaStatusFailureMapper.ToFailure(exchange.Status!.Value), exchange.Status);

    private MembershipGatewayOutcome Failed(string operation, PatronId patronId, KohaFailure failure, int? status)
    {
        LogFailure(operation, patronId.Value, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, status);
        return failure switch
        {
            KohaFailure.AuthenticationFailed => MembershipGatewayOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => MembershipGatewayOutcome.Unavailable,
            _ => MembershipGatewayOutcome.InvalidResponse,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {KohaOperation} failed in membership for patron {PatronId}: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, int patronId, string errorCode, int? kohaStatus);

    /// <summary>One answer of Koha: its status and its JSON, or the failure that left no answer.</summary>
    private sealed record Exchange(int? Status, JsonDocument? Answer, KohaFailure? Failure) : IDisposable
    {
        public void Dispose() => Answer?.Dispose();
    }
}
