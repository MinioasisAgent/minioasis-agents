using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Reservations.Adapters;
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
/// Reads one page of Koha's titles with their items with <c>listBiblio</c>, or asks whether a title exists at a position
/// of the list, and translates Koha's answer (brief 010, part 3, rules 4 and 6; brief 025, part 3; brief 027; brief 032, part 3; brief 041; brief 048, rule 5; brief 050, rule 4; ER-010).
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
internal sealed class KohaSearchTitlesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchTitlesAdapter> logger) : ISearchTitlesGateway, ICountTitlesGateway
{
    private const string Operation = "listBiblio in titles.search";
    private const string CountOperation = "listBiblio in titles.count";
    private const string EmbedHeader = "x-koha-embed";
    private const string Items = "items";
    private const string NewestFirstOrder = "-biblio_id";

    /// <summary>
    /// Reads the page with the words of <paramref name="search"/>. A word can match a copy's barcode, and Koha then
    /// embeds only the matching copy (test Koha, 26.11, 2026-12-19), so the titles of the page are read again by their
    /// numbers, with every copy, whenever the text is not empty (brief 041, rule 2 and decision 3).
    /// </summary>
    public async Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(
        TitleSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        if (search.MatchesEveryTitle)
        {
            return await ReadAsync(query: null, page, cancellationToken);
        }

        return await WithEveryCopyAsync(await ReadAsync(TextQuery(search), page, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Reads the page with the conditions of <paramref name="search"/>. When a copy field is filled, Koha embeds only the
    /// copies that meet the copy conditions (test Koha, 26.11, 2026-12-11), so the titles of the page are read again by
    /// their numbers, with every copy (brief 025, rule 5).
    /// </summary>
    public async Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(
        TitleAdvancedSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        var found = await ReadAsync(AdvancedQuery(search), page, cancellationToken);
        return search.HasCopyConditions ? await WithEveryCopyAsync(found, cancellationToken) : found;
    }

    /// <summary>
    /// Asks for the title at <paramref name="position"/> among those that match the words of <paramref name="search"/>
    /// (brief 010, part 3, rule 6). A text that is not empty is compared with the copies' barcodes, and Koha answers 500
    /// to a condition on <c>items.</c> without <c>x-koha-embed: items</c> (test Koha, 26.11, 2026-12-27), so the items
    /// are embedded for such a text, and only for it.
    /// </summary>
    public Task<bool> HasTitleAtAsync(TitleSearch search, int position, CancellationToken cancellationToken) =>
        search.MatchesEveryTitle
            ? HasTitleAtAsync(query: null, embedItems: false, position, cancellationToken)
            : HasTitleAtAsync(TextQuery(search), embedItems: true, position, cancellationToken);

    /// <summary>
    /// Asks for the title at <paramref name="position"/> among those that meet every filled field of
    /// <paramref name="search"/> (brief 010, part 3, rule 6). The items are embedded only when a copy field is filled,
    /// for the reason that the other overload gives.
    /// </summary>
    public Task<bool> HasTitleAtAsync(TitleAdvancedSearch search, int position, CancellationToken cancellationToken) =>
        HasTitleAtAsync(AdvancedQuery(search), search.HasCopyConditions, position, cancellationToken);

    /// <summary>
    /// The query of a text search (brief 010, part 3, rule 1; brief 041, rule 1; brief 048, rule 5). The search has at
    /// least one word.
    /// </summary>
    private static JsonObject TextQuery(TitleSearch search)
    {
        // Brief 010, part 3, rule 1, brief 041, rule 1, and brief 048, rule 5: every word must be contained in the title,
        // the author, the ISBN, the ISSN, or the barcode of one of the title's copies, and each word may be found in a
        // different one of them. The ISBN is compared with the word without its hyphens, the ISSN with the word in the
        // stored form when it is a whole ISSN, and the barcode with the word as typed. Koha compares the ISSN without
        // regard to letter case (test Koha, 26.11, 2026-12-20).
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
                    new JsonObject { ["issn"] = KohaQuery.Contains(word.IssnText) },
                    new JsonObject { ["items.external_id"] = KohaQuery.Contains(word.Text) },
                },
            });
        }

        return new JsonObject { ["-and"] = words };
    }

    /// <summary>The query of an advanced search (brief 025, part 3; brief 032, part 3; brief 050, rule 4).</summary>
    private static JsonObject AdvancedQuery(TitleAdvancedSearch search)
    {
        // The conditions of brief 025, part 3, rules 1, 2, and 6, one for each filled field and one for each word of a
        // text field, all of which a title must meet. The conditions on items. apply to one and the same copy. The
        // columns of the title are written without me., because Koha answers 500 to me.publisher and me.item_type when
        // the items are embedded (test Koha, 26.11, 2026-12-11).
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

        if (search.LanguageId is { } languageId)
        {
            conditions.Add(HoldsLanguage(languageId));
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

        return new JsonObject { ["-and"] = conditions };
    }

    /// <summary>
    /// Reads the titles of <paramref name="found"/> again by their numbers, in the same order, each with every copy
    /// (brief 025, rule 5; brief 041, rule 2). Nothing is read when no title was found.
    /// </summary>
    private async Task<IReadOnlyList<FoundTitle>> WithEveryCopyAsync(
        IReadOnlyList<FoundTitle> found,
        CancellationToken cancellationToken)
    {
        if (found.Count == 0)
        {
            return found;
        }

        var numbers = new JsonArray([.. found.Select(title => JsonValue.Create(title.Id.Value))]);
        return ListPage.TryCreate(1, found.Count, out var whole)
            ? await ReadAsync(new JsonObject { ["biblio_id"] = new JsonObject { ["-in"] = numbers } }, whole, cancellationToken)
            : throw KohaFailures.InvalidAnswer(logger, Operation, 200);
    }

    /// <summary>
    /// Reads the title at <paramref name="position"/> with <c>_per_page=1</c>, filtered by <paramref name="query"/> when
    /// it is given, and returns whether Koha holds one there. The answer must be a JSON array; its titles are not read.
    /// </summary>
    private async Task<bool> HasTitleAtAsync(
        JsonObject? query,
        bool embedItems,
        int position,
        CancellationToken cancellationToken)
    {
        if (!ListPage.TryCreate(position, 1, out var page))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "A position is at least 1.");
        }

        using var request = CreateRequest(query, page, embedItems);
        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, CountOperation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return answer?.RootElement is { ValueKind: JsonValueKind.Array } biblios
            ? biblios.GetArrayLength() > 0
            : throw KohaFailures.InvalidAnswer(logger, CountOperation, status);
    }

    /// <summary>
    /// The request of <c>listBiblio</c> for <paramref name="page"/>, newest first, filtered by <paramref name="query"/>
    /// when it is given, with the items embedded when <paramref name="embedItems"/> is true.
    /// </summary>
    private HttpRequestMessage CreateRequest(JsonObject? query, ListPage page, bool embedItems)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                "biblios?"
                + (query is null ? string.Empty : $"q={Uri.EscapeDataString(query.ToJsonString())}&")
                + $"{KohaPaging.Query(page)}&_order_by={Uri.EscapeDataString(NewestFirstOrder)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (embedItems)
        {
            request.Headers.Add(EmbedHeader, Items);
        }

        return request;
    }

    /// <summary>Reads one page of titles with their items, filtered by <paramref name="query"/> when it is given.</summary>
    private async Task<IReadOnlyList<FoundTitle>> ReadAsync(JsonObject? query, ListPage page, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = CreateRequest(query, page, embedItems: true);
        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        // A JSON array of objects, each with a positive biblio_id and an array items of objects. title, author, isbn,
        // and item_type are each a string, null, or missing; an empty string is read as null. Each item is read as
        // KohaTitleShelfAdapter.ReadCopy reads it (brief 010, part 3, rule 7), and its checkouts as
        // KohaTitleJson.TryReadCheckouts reads them (brief 027, rules 2 and 4). Any other answer is invalid.
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } biblios)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation, status);
        }

        var titles = new List<FoundTitle>();
        foreach (var biblio in biblios.EnumerateArray())
        {
            if (biblio.ValueKind != JsonValueKind.Object
                || !biblio.TryGetProperty("biblio_id", out var biblioId)
                || biblioId.ValueKind != JsonValueKind.Number
                || !biblioId.TryGetInt32(out var number)
                || !TitleId.TryCreate(number, out var titleId)
                || !biblio.TryGetProperty(Items, out var items)
                || ReadCopies(items) is not { } copies
                || !TryOptionalText(biblio, "title", out var title)
                || !TryOptionalText(biblio, "author", out var author)
                || !TryOptionalText(biblio, "isbn", out var isbn)
                || !TryOptionalText(biblio, "item_type", out var materialTypeCode)
                || !KohaTitleJson.TryReadTimestamp(biblio, out var lastModified))
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, status);
            }

            titles.Add(new FoundTitle(titleId, title, author, isbn, materialTypeCode, copies, lastModified));
        }

        return titles;
    }

    /// <summary>The column of Koha's title or of its item that a text field searches.</summary>
    private static string Column(TitleTextField field) => field switch
    {
        TitleTextField.Title => "title",
        TitleTextField.Author => "author",
        TitleTextField.Isbn => "isbn",
        TitleTextField.Issn => "issn",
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
        if (list.Field == TitleListField.Tag)
        {
            return new JsonObject { ["collection_title"] = KohaQuery.HoldsTag(list.EntryIds) };
        }

        var numbers = list.EntryIds.Select(entryId => entryId.ToString(CultureInfo.InvariantCulture)).ToList();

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
    /// The condition that a title holds a language (brief 050, rule 4). <c>collection_volume</c> holds the codes of the
    /// title's <c>041 $a</c> subfields, joined with <c>" | "</c>, once the maintainer maps <c>041 $a</c> to
    /// <c>biblioitems.collectionvolume</c> (decision 3). None of the three codes contains another, so "contains" finds
    /// exactly the titles that hold the code (decision 4).
    /// </summary>
    private static JsonObject HoldsLanguage(string languageCode) =>
        new()
        {
            ["collection_volume"] = KohaQuery.Contains(languageCode)
        };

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

    /// <summary>Each embedded item, or <c>null</c> when the items are not an array of valid items.</summary>
    private static List<FoundCopy>? ReadCopies(JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var copies = new List<FoundCopy>();
        foreach (var item in items.EnumerateArray())
        {
            if (KohaTitleShelfAdapter.ReadCopy(item) is not { } copy
                || !KohaTitleJson.TryReadCheckouts(item, out var checkouts))
            {
                return null;
            }

            copies.Add(new FoundCopy(copy, checkouts));
        }

        return copies;
    }

    /// <summary>
    /// A string, <c>null</c>, or a missing property; an empty string gives <c>null</c>. Any other value is not valid.
    /// </summary>
    private static bool TryOptionalText(JsonElement properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var text = element.GetString();
        value = string.IsNullOrEmpty(text) ? null : text;
        return true;
    }
}
