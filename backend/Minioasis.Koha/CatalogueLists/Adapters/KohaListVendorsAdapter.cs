using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Reads Koha's vendors with one <c>listVendors</c> request: those of one type for a search of a catalogue list and for
/// the entries that have a given name (brief 026, part 3), and those with given numbers, of any type (brief 032, part
/// 3). Koha's answer is translated here (ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated method does not return the
/// header <c>X-Total-Count</c>, and because it reads every vendor into the generated type, although only the number and
/// the name are used. It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the
/// path and with the parameters of <c>listVendors</c> in <c>contracts/vendors.openapi.json</c> (EX-001). Koha filters
/// with the query <c>q</c> on <c>type</c> and <c>name</c>, compares the name without regard to letter case, both with
/// <c>-like</c> and for an exact match, orders with <c>_order_by</c>, and counts only the filtered vendors in
/// <c>X-Total-Count</c> (test Koha, 26.11, 2026-12-11; brief 026, decision 1). It finds vendors by number with
/// <c>-in</c> on <c>id</c>. The URL holds the search text or the name, so no log line of this class holds the URL.
/// </remarks>
internal sealed class KohaListVendorsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListVendorsAdapter> logger) : ISearchCatalogueListGateway, IFindCatalogueEntryGateway, IReadCatalogueEntriesGateway
{
    private const string NameOrder = "name";

    /// <summary>
    /// The page size of the read for a name. Only entries with the same name are returned, and Minioasis refuses a
    /// second one (rule 3), so a page of this size holds them all; it is sent so that Koha's own default page size does
    /// not matter.
    /// </summary>
    private const int SameNamePageSize = 100;

    public async Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(page);

        var conditions = new JsonArray { TypeCondition(list) };
        foreach (var word in search.Words)
        {
            conditions.Add(new JsonObject { ["name"] = KohaQuery.Contains(word) });
        }

        var (entries, total) = await ListAsync(
            conditions,
            $"{KohaPaging.Query(page)}&_order_by={NameOrder}",
            "search",
            cancellationToken);
        return total is { } count && count >= entries.Count
            ? new ListedPage<CatalogueEntry>(count, Plain(entries))
            : throw KohaFailures.InvalidAnswer(logger, Operation("search"), 200);
    }

    public async Task<IReadOnlyList<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        var conditions = new JsonArray { TypeCondition(list), new JsonObject { ["name"] = name } };
        var (entries, _) = await ListAsync(conditions, $"_per_page={SameNamePageSize}", "find", cancellationToken);
        return Plain(entries);
    }

    /// <summary>
    /// Reads the vendors whose <c>id</c> is one of <paramref name="entryIds"/>, with a page that holds them all, and
    /// gives each the catalogue list of its type (brief 032, part 3).
    /// </summary>
    public async Task<IReadOnlyList<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        if (entryIds.Count == 0)
        {
            throw new ArgumentException("At least one number is needed.", nameof(entryIds));
        }

        var numbers = new JsonArray([.. entryIds.Select(entryId => JsonValue.Create(entryId.Value))]);
        var conditions = new JsonArray { new JsonObject { ["id"] = new JsonObject { ["-in"] = numbers } } };
        var (entries, _) = await ListAsync(
            conditions,
            $"_per_page={entryIds.Count.ToString(CultureInfo.InvariantCulture)}",
            "read by number",
            cancellationToken);
        return entries;
    }

    private static List<CatalogueEntry> Plain(List<CatalogueEntryOfList> entries) =>
        [.. entries.Select(entry => new CatalogueEntry(entry.Id, entry.Name))];

    private static JsonObject TypeCondition(CatalogueList list) => new() { ["type"] = KohaVendorTypes.Of(list) };

    /// <summary>
    /// Sends one <c>listVendors</c> request whose query joins <paramref name="conditions"/> with <c>-and</c>, and reads
    /// the vendors and the header <c>X-Total-Count</c>. An answer that is not a usable 200 is a
    /// <see cref="KohaFailedException"/>, logged with <paramref name="purpose"/>.
    /// </summary>
    private async Task<(List<CatalogueEntryOfList> Entries, int? Total)> ListAsync(
        JsonArray conditions,
        string parameters,
        string purpose,
        CancellationToken cancellationToken)
    {
        var query = new JsonObject { ["-and"] = conditions };
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                $"acquisitions/vendors?q={Uri.EscapeDataString(query.ToJsonString())}&{parameters}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation(purpose), status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return ReadEntries(answer) is { } entries
            ? (entries, KohaPaging.TotalCount(response))
            : throw KohaFailures.InvalidAnswer(logger, Operation(purpose), status);
    }

    /// <summary>
    /// A JSON array of objects, each with a positive <c>id</c> and a <c>name</c> that is a string. Any other answer, or
    /// a name that cannot be read as text, is an invalid response (<c>null</c>). The <c>type</c> gives the catalogue
    /// list; a type that is missing, not a string, or of no list gives none.
    /// </summary>
    private static List<CatalogueEntryOfList>? ReadEntries(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } vendors)
        {
            return null;
        }

        var entries = new List<CatalogueEntryOfList>();
        foreach (var vendor in vendors.EnumerateArray())
        {
            if (vendor.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(vendor);
            if (!properties.TryGetValue("id", out var id)
                || id.ValueKind != JsonValueKind.Number
                || !id.TryGetInt32(out var number)
                || number <= 0
                || ReadableJson.Text(properties, "name") is not { } name)
            {
                return null;
            }

            entries.Add(new CatalogueEntryOfList(number, name, KohaVendorTypes.ListOf(ReadableJson.Text(properties, "type"))));
        }

        return entries;
    }

    private static string Operation(string purpose) => $"listVendors for the {purpose} of a catalogue list";
}
