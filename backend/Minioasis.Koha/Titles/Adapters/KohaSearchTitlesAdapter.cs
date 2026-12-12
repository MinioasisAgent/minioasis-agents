using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads one page of Koha's titles with their items with one <c>listBiblio</c> request, and translates Koha's answer
/// into an outcome (brief 010, part 3; brief 027; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives the answer 200 of
/// <c>listBiblio</c> no schema, so a generated method would return nothing, and because the generated code cannot send
/// <c>x-koha-embed</c>. It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the
/// path and with the parameters of <c>listBiblio</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). Koha
/// answers 406 without <c>Accept: application/json</c> (test Koha, 26.11, 2026-12-09). Koha filters with the query
/// <c>q</c> and orders with <c>_order_by</c> before it pages, so each page continues the previous one (test Koha,
/// 26.11, 2026-12-10). The URL holds the search text, so no log line of this class holds the URL.
/// </remarks>
internal sealed partial class KohaSearchTitlesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchTitlesAdapter> logger) : ISearchTitlesGateway
{
    private const string EmbedHeader = "x-koha-embed";
    private const string Items = "items";
    private const string NewestFirstOrder = "-biblio_id";

    public async Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(
        TitleSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(page);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                "biblios?"
                + (search.MatchesEveryTitle ? string.Empty : $"q={Uri.EscapeDataString(Query(search).ToJsonString())}&")
                + $"{KohaPaging.Query(page)}&_order_by={Uri.EscapeDataString(NewestFirstOrder)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(EmbedHeader, Items);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadTitles(answer) is { } titles
                ? ListGatewayResult<FoundTitle>.Listed(titles)
                : Failed(KohaFailure.InvalidResponse, status);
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
    /// The query of brief 010, part 3, rule 1: every word must be contained in the title, the author, or the ISBN, and
    /// each word may be found in a different one of them. The ISBN is compared with the word without its hyphens.
    /// </summary>
    private static JsonObject Query(TitleSearch search)
    {
        var words = new JsonArray();
        foreach (var word in search.Words)
        {
            words.Add(new JsonObject
            {
                ["-or"] = new JsonArray
                {
                    new JsonObject { ["title"] = KohaQuery.Contains(word.Text) },
                    new JsonObject { ["author"] = KohaQuery.Contains(word.Text) },
                    new JsonObject { ["isbn"] = KohaQuery.Contains(word.IsbnText) },
                },
            });
        }

        return new JsonObject { ["-and"] = words };
    }

    /// <summary>
    /// A JSON array of objects, each with a positive <c>biblio_id</c> and an array <c>items</c> of objects. <c>title</c>,
    /// <c>author</c>, <c>isbn</c>, and <c>item_type</c> are each a string, <c>null</c>, or missing; an empty string is
    /// read as <c>null</c>. <c>timestamp</c> is read as <see cref="KohaTitleJson.TryReadTimestamp"/> reads it, and each
    /// item's checkouts as <see cref="KohaTitleJson.TryReadCheckouts"/> reads them (brief 027, rules 2 and 4). Any other
    /// answer, or a string that cannot be read as text, is an invalid response (<c>null</c>).
    /// </summary>
    private static List<FoundTitle>? ReadTitles(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } biblios)
        {
            return null;
        }

        var titles = new List<FoundTitle>();
        foreach (var biblio in biblios.EnumerateArray())
        {
            if (biblio.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(biblio);
            if (!properties.TryGetValue("biblio_id", out var biblioId)
                || biblioId.ValueKind != JsonValueKind.Number
                || !biblioId.TryGetInt32(out var number)
                || !TitleId.TryCreate(number, out var titleId)
                || !properties.TryGetValue(Items, out var items)
                || ReadCheckouts(items) is not { } copies
                || !TryOptionalText(properties, "title", out var title)
                || !TryOptionalText(properties, "author", out var author)
                || !TryOptionalText(properties, "isbn", out var isbn)
                || !TryOptionalText(properties, "item_type", out var materialTypeCode)
                || !KohaTitleJson.TryReadTimestamp(properties, out var lastModified))
            {
                return null;
            }

            titles.Add(new FoundTitle(titleId, title, author, isbn, materialTypeCode, copies, lastModified));
        }

        return titles;
    }

    /// <summary>The checkouts of each embedded item, or <c>null</c> when the items are not an array of valid items.</summary>
    private static List<CheckoutSummary>? ReadCheckouts(JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var copies = new List<CheckoutSummary>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !KohaTitleJson.TryReadCheckouts(ReadableJson.Properties(item), out var checkouts))
            {
                return null;
            }

            copies.Add(checkouts);
        }

        return copies;
    }

    /// <summary>
    /// A string, <c>null</c>, or a missing property; an empty string gives <c>null</c>. A string that cannot be read as
    /// text, and any other value, are not valid.
    /// </summary>
    private static bool TryOptionalText(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        var text = ReadableJson.Text(element);
        value = string.IsNullOrEmpty(text) ? null : text;
        return text is not null;
    }

    private ListGatewayResult<FoundTitle> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<FoundTitle>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listBiblio failed in titles.search: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
