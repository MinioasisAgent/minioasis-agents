using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads one title from Koha with three requests, and translates Koha's answers into an outcome (brief 013, rules 8 and
/// 10; brief 027; ER-010): the record as MARC-in-JSON (<c>getBiblio</c>), the record again as JSON for its
/// <c>creation_date</c> and <c>timestamp</c> (<c>getBiblio</c>), and its items with their statuses and current loans
/// (<c>getBiblioItems</c>; brief 031, part 3; brief 034, decision 4).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because Koha's contract gives <c>getBiblio</c> no
/// response schema, and because the generated <c>getBiblioItems</c> cannot send <c>x-koha-embed</c>, which
/// <c>backend/nswag.json</c> excludes. They go through the same <see cref="HttpClient"/> and handlers as the generated
/// clients, to the paths and with the parameters of <c>getBiblio</c> and <c>getBiblioItems</c> in
/// <c>contracts/official_koha_openapi.json</c> (EX-001). Koha computes an item's <c>_status</c> only on
/// <c>getBiblioItems</c> with <c>x-koha-embed: _status</c> (test Koha, 26.11, 2026-12-11; brief 027, decision 1).
/// </remarks>
internal sealed partial class KohaGetTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetTitleAdapter> logger) : IGetTitleGateway
{
    private const string Json = "application/json";
    private const string EmbedHeader = "x-koha-embed";

    /// <summary>The item's status and its current loan (brief 027, decision 1; brief 031, part 3).</summary>
    private const string StatusEmbed = "_status,checkout";

    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const string EveryEntry = "_per_page=-1";

    public async Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        var biblio = "biblios/" + titleId.Value.ToString(CultureInfo.InvariantCulture);
        try
        {
            StoredTitle title;
            var (status, answer) = await GetAsync(biblio, KohaMarcTitleRecord.MediaType, embed: null, cancellationToken);
            using (answer)
            {
                if (status != 200)
                {
                    return Failed(Translate(status, HasNotFoundCode(answer)), status);
                }

                if (answer is null || KohaMarcTitleRecord.Read(answer.RootElement) is not { } record)
                {
                    return Failed(GetTitleOutcome.InvalidResponse, status);
                }

                title = record;
            }

            DateTimeOffset? lastModified;
            DateOnly? dateAdded;
            (status, answer) = await GetAsync(biblio, Json, embed: null, cancellationToken);
            using (answer)
            {
                if (status != 200)
                {
                    return Failed(Translate(status, HasNotFoundCode(answer)), status);
                }

                if (!TryReadTimes(answer, out dateAdded, out lastModified))
                {
                    return Failed(GetTitleOutcome.InvalidResponse, status);
                }
            }

            (status, answer) = await GetAsync($"{biblio}/items?{EveryEntry}", Json, StatusEmbed, cancellationToken);
            using (answer)
            {
                if (status != 200)
                {
                    return Failed(Translate(status, HasNotFoundCode(answer)), status);
                }

                return ReadCopies(answer) is { } copies
                    ? GetTitleGatewayResult.Found(title, lastModified, copies, dateAdded)
                    : Failed(GetTitleOutcome.InvalidResponse, status);
            }
        }
        catch (KohaAuthenticationException)
        {
            return Failed(GetTitleOutcome.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(GetTitleOutcome.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(GetTitleOutcome.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 001, part 3, which rule 10 applies to the reads: a 404 is "not found" only when its
    /// body has <c>error_code</c> <c>not_found</c>. A 401 arrives here only after the one retry.
    /// </summary>
    private static GetTitleOutcome Translate(int status, bool notFound) => status switch
    {
        401 or 403 => GetTitleOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => GetTitleOutcome.Unavailable,
        404 when notFound => GetTitleOutcome.NotFound,
        _ => GetTitleOutcome.InvalidResponse,
    };

    /// <summary>Koha's status code and its answer as JSON, or <c>null</c> as the answer when it is not JSON.</summary>
    private async Task<(int Status, JsonDocument? Answer)> GetAsync(
        string path,
        string mediaType,
        string? embed,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
        if (embed is not null)
        {
            request.Headers.Add(EmbedHeader, embed);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        return ((int)response.StatusCode, await KohaJsonBody.ReadAsync(response, cancellationToken));
    }

    /// <summary>
    /// The <c>creation_date</c> and the <c>timestamp</c> of a JSON object, as <see cref="KohaTitleJson.TryReadDate"/>
    /// and <see cref="KohaTitleJson.TryReadTimestamp"/> read them (brief 034, decision 4).
    /// </summary>
    private static bool TryReadTimes(JsonDocument? answer, out DateOnly? dateAdded, out DateTimeOffset? lastModified)
    {
        dateAdded = null;
        lastModified = null;
        return answer?.RootElement is { ValueKind: JsonValueKind.Object } biblio
            && KohaTitleJson.TryReadDate(ReadableJson.Properties(biblio), "creation_date", out dateAdded)
            && KohaTitleJson.TryReadTimestamp(ReadableJson.Properties(biblio), out lastModified);
    }

    /// <summary>
    /// Every item of the title, or <c>null</c> when the answer is not a JSON array of items. An item is an object with a
    /// positive <c>item_id</c>; <c>external_id</c>, <c>callnumber</c>, and <c>acquisition_source</c> are each a string,
    /// <c>null</c>, or missing; the price, the status, the checkouts, and the loan are read as
    /// <see cref="KohaLoanJson.TryReadPrice"/>, <see cref="KohaTitleJson.ReadStatus"/>,
    /// <see cref="KohaTitleJson.TryReadCheckouts"/>, and <see cref="KohaTitleJson.TryReadLoan"/> read them; the
    /// <c>acquisition_date</c> and the <c>timestamp</c> as <see cref="KohaTitleJson.TryReadDate"/> and
    /// <see cref="KohaTitleJson.TryReadTimestamp"/> read them (brief 034, decision 4).
    /// </summary>
    private static List<CopyWithCirculation>? ReadCopies(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            return null;
        }

        var copies = new List<CopyWithCirculation>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(item);
            if (!properties.TryGetValue("item_id", out var itemId)
                || itemId.ValueKind != JsonValueKind.Number
                || !itemId.TryGetInt32(out var id)
                || id <= 0
                || !TryOptionalText(properties, "external_id", out var barcode)
                || !TryOptionalText(properties, "callnumber", out var shelfMark)
                || !TryOptionalText(properties, "acquisition_source", out var source)
                || !KohaLoanJson.TryReadPrice(properties, out var price)
                || KohaTitleJson.ReadStatus(properties) is not { } status
                || !KohaTitleJson.TryReadCheckouts(properties, out var checkouts)
                || !KohaTitleJson.TryReadLoan(properties, out var loan)
                || !KohaTitleJson.TryReadDate(properties, "acquisition_date", out var dateAdded)
                || !KohaTitleJson.TryReadTimestamp(properties, out var lastModified))
            {
                return null;
            }

            copies.Add(new CopyWithCirculation(
                new StoredCopy(id, barcode, shelfMark, KohaCopySource.Read(source), price),
                status,
                checkouts,
                loan,
                dateAdded,
                lastModified));
        }

        return copies;
    }

    /// <summary>A string, <c>null</c>, or a missing property. A string that cannot be read as text is not valid.</summary>
    private static bool TryOptionalText(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        value = ReadableJson.Text(element);
        return value is not null;
    }

    private static bool HasNotFoundCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") == "not_found";

    private GetTitleGatewayResult Failed(GetTitleOutcome outcome, int? statusCode)
    {
        if (outcome != GetTitleOutcome.NotFound)
        {
            LogFailure(outcome, statusCode);
        }

        return GetTitleGatewayResult.Failed(outcome);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getBiblio or getBiblioItems failed in titles.get: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(GetTitleOutcome outcome, int? kohaStatus);
}
