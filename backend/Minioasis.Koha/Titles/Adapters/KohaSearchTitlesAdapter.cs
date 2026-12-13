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
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads one page of Koha's titles with their items with <c>listBiblio</c>, and translates Koha's answer into an
/// outcome (brief 010, part 3; brief 025, part 3; brief 027; brief 032, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives the answer 200 of
/// <c>listBiblio</c> no schema, so a generated method would return nothing, and because the generated code cannot send
/// <c>x-koha-embed</c>. It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the
/// path and with the parameters of <c>listBiblio</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). Koha
/// answers 406 without <c>Accept: application/json</c> (test Koha, 26.11, 2026-12-09). Koha filters with the query
/// <c>q</c> and orders with <c>_order_by</c> before it pages, so each page continues the previous one (test Koha,
/// 26.11, 2026-12-10). The URL holds the search values, so no log line of this class holds the URL.
/// </remarks>
internal sealed partial class KohaSearchTitlesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchTitlesAdapter> logger) : ISearchTitlesGateway
{
    private const string EmbedHeader = "x-koha-embed";
    private const string Items = "items";
    private const string NewestFirstOrder = "-biblio_id";

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(
        TitleSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(page);

        return ReadAsync(search.MatchesEveryTitle ? null : Query(search), page, cancellationToken);
    }

    /// <summary>
    /// Reads the page with the conditions of <paramref name="search"/>. When a copy field is filled, Koha embeds only the
    /// copies that meet the copy conditions (test Koha, 26.11, 2026-12-11), so the titles of the page are read again by
    /// their numbers, with every copy (brief 025, rule 5).
    /// </summary>
    public async Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(
        TitleAdvancedSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(page);

        var found = await ReadAsync(new JsonObject { ["-and"] = Conditions(search) }, page, cancellationToken);
        if (!search.HasCopyConditions || !found.IsListed || found.Entries.Count == 0)
        {
            return found;
        }

        var numbers = new JsonArray([.. found.Entries.Select(title => JsonValue.Create(title.Id.Value))]);
        return ListPage.TryCreate(1, found.Entries.Count, out var whole)
            ? await ReadAsync(new JsonObject { ["biblio_id"] = new JsonObject { ["-in"] = numbers } }, whole, cancellationToken)
            : Failed(KohaFailure.InvalidResponse, statusCode: 200);
    }

    /// <summary>Reads one page of titles with their items, filtered by <paramref name="query"/> when it is given.</summary>
    private async Task<ListGatewayResult<FoundTitle>> ReadAsync(JsonObject? query, ListPage page, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                "biblios?"
                + (query is null ? string.Empty : $"q={Uri.EscapeDataString(query.ToJsonString())}&")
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
    /// The conditions of brief 025, part 3, rules 1, 2, and 6, one for each filled field and one for each word of a text
    /// field, all of which a title must meet. The conditions on <c>items.</c> apply to one and the same copy. The
    /// columns of the title are written without <c>me.</c>, because Koha answers 500 to <c>me.publisher</c> and
    /// <c>me.item_type</c> when the items are embedded (test Koha, 26.11, 2026-12-11).
    /// </summary>
    private static JsonArray Conditions(TitleAdvancedSearch search)
    {
        var conditions = new JsonArray();
        foreach (var text in search.Texts)
        {
            foreach (var word in text.Words)
            {
                conditions.Add(new JsonObject { [Column(text.Field)] = KohaQuery.Contains(word) });
            }
        }

        foreach (var list in search.ListEntries)
        {
            conditions.Add(ListCondition(list));
        }

        if (search.MaterialTypeId is { } materialTypeId)
        {
            conditions.Add(new JsonObject { ["item_type"] = materialTypeId });
        }

        if (search.DateAdded.IsFilled)
        {
            conditions.Add(new JsonObject { ["creation_date"] = KohaQuery.Between(search.DateAdded) });
        }

        if (search.CopyStatus is { } copyStatus)
        {
            conditions.Add(Status(copyStatus));
        }

        return conditions;
    }

    /// <summary>The column of Koha's title or of its item that a text field searches.</summary>
    private static string Column(TitleTextField field) => field switch
    {
        TitleTextField.Title => "title",
        TitleTextField.Author => "author",
        TitleTextField.Isbn => "isbn",
        TitleTextField.CopyBarcode => "items.external_id",
        TitleTextField.CopyShelfMark => "items.callnumber",
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "A field without a column."),
    };

    /// <summary>
    /// The condition of a list field (brief 032, part 3): the place holds one of the entries' numbers, written in
    /// decimal. The publisher, the series, and the copy's source are each one column, compared with <c>-in</c>. A
    /// title's tags are joined with <c>" | "</c> in <c>collection_title</c> once the maintainer maps <c>690 $a</c> to
    /// <c>biblioitems.collectiontitle</c>, so a tag is found with one <c>-regexp</c> condition that matches a whole
    /// number between separators (decision 4).
    /// </summary>
    private static JsonObject ListCondition(TitleListCondition list)
    {
        var numbers = list.EntryIds.Select(entryId => entryId.ToString(CultureInfo.InvariantCulture)).ToList();
        if (list.Field == TitleListField.Tag)
        {
            return new JsonObject
            {
                ["collection_title"] = new JsonObject
                {
                    ["-regexp"] = $"(^| [|] )({string.Join('|', numbers)})( [|] |$)",
                },
            };
        }

        var column = list.Field switch
        {
            TitleListField.Publisher => "publisher",
            TitleListField.Series => "series_title",
            TitleListField.CopySource => "items.acquisition_source",
            _ => throw new ArgumentOutOfRangeException(nameof(list), list.Field, "A list field without a column."),
        };
        return new JsonObject
        {
            [column] = new JsonObject { ["-in"] = new JsonArray([.. numbers.Select(number => JsonValue.Create(number))]) },
        };
    }

    /// <summary>
    /// The condition of a copy status (rule 6): the copy's <c>checked_out_date</c> is set, or its status field is not 0.
    /// </summary>
    private static JsonObject Status(CopyStatusFilter status) => status switch
    {
        CopyStatusFilter.CheckedOut => new JsonObject { ["items.checked_out_date"] = new JsonObject { ["!="] = null } },
        CopyStatusFilter.Lost => new JsonObject { ["items.lost_status"] = new JsonObject { ["!="] = 0 } },
        CopyStatusFilter.Withdrawn => new JsonObject { ["items.withdrawn"] = new JsonObject { ["!="] = 0 } },
        CopyStatusFilter.Damaged => new JsonObject { ["items.damaged_status"] = new JsonObject { ["!="] = 0 } },
        CopyStatusFilter.NotForLoan => new JsonObject { ["items.not_for_loan_status"] = new JsonObject { ["!="] = 0 } },
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "An unknown copy status."),
    };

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
