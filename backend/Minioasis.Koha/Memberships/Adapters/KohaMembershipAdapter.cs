using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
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
/// Reads a patron's membership from Koha and makes the writes of brief 029 (rules 5, 7, 9, and 11) and the deletion of the
/// attribute <c>TERMINATED</c> of brief 030 (rule 8), and translates Koha's
/// answers (ER-010). An answer that cannot be used is thrown as a <c>KohaFailedException</c>. Each write is sent one time and is never repeated (EX-010).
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
internal sealed class KohaMembershipAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaMembershipAdapter> logger) : IMembershipGateway
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string NotFound = "not_found";

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, <c>surname</c> as a string or <c>null</c>, <c>expiry_date</c> as a date, and
    /// <c>extended_attributes</c> as an array, is the membership. The attributes are read by <see cref="TryBooking"/>,
    /// <see cref="TryTermination"/>, and <see cref="ReadPaidFee"/>. Any other answer is an invalid response, and nothing is
    /// written.
    /// </summary>
    public async Task<StoredMembership?> ReadMembershipAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        using var exchange = await SendAsync(HttpMethod.Get, $"patrons/{patronId}", body: null, cancellationToken, embedAttributes: true);
        if (exchange.Status == 404 && ErrorCode(exchange.Answer) == NotFound)
        {
            return null;
        }

        if (exchange.Status != 200)
        {
            throw KohaFailures.Status(logger, Operation("getPatron", patronId), exchange.Status);
        }

        if (exchange.Answer?.RootElement is not { ValueKind: JsonValueKind.Object } patron
            || !patron.TryGetProperty("patron_id", out var id)
            || id.ValueKind != JsonValueKind.Number
            || !id.TryGetInt32(out var number)
            || number != patronId.Value
            || Text(patron, "category_id") is not { Length: > 0 } categoryCode
            || Text(patron, "library_id") is not { Length: > 0 } libraryCode
            || !patron.TryGetProperty("surname", out var surname)
            || surname.ValueKind is not (JsonValueKind.Null or JsonValueKind.String)
            || !DateOnly.TryParseExact(Text(patron, "expiry_date"), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiryDate)
            || !TryBooking(patron, out var booking)
            || !TryTermination(patron, out var terminationId))
        {
            throw KohaFailures.InvalidAnswer(logger, Operation("getPatron", patronId), exchange.Status);
        }

        return new StoredMembership(surname.GetString(), libraryCode, categoryCode, expiryDate, booking, terminationId, ReadPaidFee(patron));
    }

    public async Task<ChargeId> ChargeAsync(
        PatronId patronId,
        MembershipCharge kind,
        decimal amount,
        CancellationToken cancellationToken)
    {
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
            throw KohaFailures.Status(logger, Operation("addPatronDebit", patronId), exchange.Status);
        }

        // Without its number, the payment could not be set against the charge.
        return exchange.Answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("account_line_id", out var id)
            && id.ValueKind == JsonValueKind.Number
            && id.TryGetInt32(out var number)
            && ChargeId.TryCreate(number.ToString(CultureInfo.InvariantCulture), out var chargeId)
                ? chargeId
                : throw KohaFailures.InvalidAnswer(logger, Operation("addPatronDebit", patronId), exchange.Status);
    }

    public async Task BookPatronTypeAsync(
        PatronId patronId,
        string patronTypeId,
        DateOnly from,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.NextType,
            ["value"] = KohaNextTypeValue.Format(patronTypeId, from),
        };
        await AddAttributeAsync(patronId, body, cancellationToken);
    }

    public async Task UpdateMembershipAsync(
        PatronId patronId,
        StoredMembership stored,
        MembershipUpdate update,
        CancellationToken cancellationToken)
    {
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
        if (exchange.Status is not (200 or 204))
        {
            throw KohaFailures.Status(logger, Operation("updatePatron", patronId), exchange.Status);
        }
    }

    public async Task RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken)
    {
        using var exchange = await SendAsync(
            HttpMethod.Delete,
            $"patrons/{patronId}/extended_attributes/{attributeId.ToString(CultureInfo.InvariantCulture)}",
            body: null,
            cancellationToken);

        // Koha answers 404 not_found for an attribute that is already gone, for example after another read removed it.
        if (exchange.Status != 204 && !(exchange.Status == 404 && ErrorCode(exchange.Answer) == NotFound))
        {
            throw KohaFailures.Status(logger, Operation("deletePatronAttribute", patronId), exchange.Status);
        }
    }

    public async Task AddPaidFeeAsync(PatronId patronId, PaidFee paidFee, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.TermFee,
            ["value"] = KohaTermFeeValue.Format(paidFee),
        };
        await AddAttributeAsync(patronId, body, cancellationToken);
    }

    public async Task RecordPaymentAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["credit_type"] = "PAYMENT",
            ["amount"] = amount,
            ["account_lines_ids"] = new JsonArray(chargeId.Value),
            ["library_id"] = options.Value.LibraryId,
        };
        using var exchange = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/account/credits", body, cancellationToken);
        if (exchange.Status != 201)
        {
            throw KohaFailures.Status(logger, Operation("addPatronCredit", patronId), exchange.Status);
        }
    }

    private async Task AddAttributeAsync(PatronId patronId, JsonObject body, CancellationToken cancellationToken)
    {
        using var exchange = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/extended_attributes", body, cancellationToken);
        if (exchange.Status != 201)
        {
            throw KohaFailures.Status(logger, Operation("addPatronAttribute", patronId), exchange.Status);
        }
    }

    /// <summary>Sends one request and reads the answer as JSON.</summary>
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

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        return new Exchange((int)response.StatusCode, await KohaJsonBody.ReadAsync(response, cancellationToken));
    }

    /// <summary>The first attribute <c>NEXT_TYPE</c> as a booking, <c>null</c> when there is none, or false when it cannot be read.</summary>
    private static bool TryBooking(JsonElement patron, out StoredBooking? booking)
    {
        booking = null;
        if (!patron.TryGetProperty(KohaPatronJson.ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var element in attributes.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (Text(element, "type") != KohaPatronAttributeTypes.NextType)
            {
                continue;
            }

            if (!element.TryGetProperty("extended_attribute_id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out var attributeId)
                || attributeId <= 0
                || !KohaNextTypeValue.TryParse(Text(element, "value"), out var patronTypeId, out var from))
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
    private static bool TryTermination(JsonElement patron, out int? terminationId)
    {
        terminationId = null;
        foreach (var element in patron.GetProperty(KohaPatronJson.ExtendedAttributes).EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (Text(element, "type") != KohaPatronAttributeTypes.Terminated)
            {
                continue;
            }

            if (!element.TryGetProperty("extended_attribute_id", out var idElement)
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

    /// <summary>
    /// The first attribute <c>TERM_FEE</c> (brief 029, rule 11), or <c>null</c> when there is none. A value that cannot be
    /// read keeps the attribute's number, so that the next save replaces it, and never fails the read of the membership.
    /// <see cref="TryBooking"/> has already checked that the array is there.
    /// </summary>
    private static StoredPaidFee? ReadPaidFee(JsonElement patron)
    {
        foreach (var element in patron.GetProperty(KohaPatronJson.ExtendedAttributes).EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.Object
                && Text(element, "type") == KohaPatronAttributeTypes.TermFee
                && element.TryGetProperty("extended_attribute_id", out var id)
                && id.ValueKind == JsonValueKind.Number
                && id.TryGetInt32(out var attributeId))
            {
                return new StoredPaidFee(attributeId, KohaTermFeeValue.Parse(Text(element, "value")));
            }
        }

        return null;
    }

    /// <summary>The <c>error_code</c> of an error answer, or <c>null</c> when it has none.</summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            ? Text(root, "error_code")
            : null;

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>The Koha operation and the patron, as a failure names them; the patron's number is not personal data.</summary>
    private static string Operation(string kohaOperation, PatronId patronId) => $"{kohaOperation} for patron {patronId}";

    /// <summary>One answer of Koha: its status and its JSON.</summary>
    private sealed record Exchange(int Status, JsonDocument? Answer) : IDisposable
    {
        public void Dispose() => Answer?.Dispose();
    }
}
