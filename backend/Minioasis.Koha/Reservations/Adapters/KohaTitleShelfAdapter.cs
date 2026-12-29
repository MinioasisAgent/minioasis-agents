using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// The two reads of a title that decide whether a copy is on the shelf (brief 023, part 3, rules 3, 4, and 10):
/// <c>getBiblioItems</c> reads the title's copies, and <c>listHolds</c> reads the title's current holds. Koha's answers
/// are translated here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, because the generated methods cannot send
/// <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes, and <c>contracts/holds.openapi.json</c> has no
/// generated client. The paths, parameters, and fields come from <c>getBiblioItems</c> in
/// <c>contracts/biblios.openapi.json</c> and from <c>listHolds</c> in <c>contracts/holds.openapi.json</c> (EX-001). No
/// log line holds patron data.
/// </remarks>
internal sealed class KohaTitleShelfAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaTitleShelfAdapter> logger) : ITitleShelfGateway
{
    private const string GetBiblioItems = "getBiblioItems in reservations";
    private const string ListHolds = "listHolds in reservations";

    /// <summary>
    /// <c>GET /biblios/{biblio_id}/items</c> with the title embedded and Koha's paging turned off. A 404 whose
    /// <c>error_code</c> is <c>not_found</c> is a title that Koha does not have, and gives <c>null</c> (rule 3). Each
    /// item needs a positive <c>item_id</c>, and <c>lost_status</c>, <c>withdrawn</c>, and
    /// <c>effective_not_for_loan_status</c> as whole numbers; anything else is an invalid response, so that no copy is
    /// left out. A copy is checked out when
    /// its <c>checked_out_date</c> is a string. Its barcode is its <c>external_id</c>. The title is that of the first
    /// embedded <c>biblio</c>.
    /// </summary>
    public async Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        using var request = Get($"biblios/{titleId}/items?_per_page=-1");
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio.title");
        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 404 && KohaLoanJson.IsNotFound(answer))
        {
            return null;
        }

        if (status != 200)
        {
            throw KohaFailures.Status(logger, GetBiblioItems, status);
        }

        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            throw KohaFailures.InvalidAnswer(logger, GetBiblioItems, status);
        }

        string? title = null;
        var copies = new List<TitleCopy>();
        foreach (var item in items.EnumerateArray())
        {
            if (ReadCopy(item) is not { } copy)
            {
                throw KohaFailures.InvalidAnswer(logger, GetBiblioItems, status);
            }

            title ??= KohaHoldJson.Embedded(item, "biblio") is { } biblio ? KohaHoldJson.TextOrNull(biblio, "title") : null;
            copies.Add(copy);
        }

        return new TitleCopies(title, copies);
    }

    /// <summary>
    /// <c>GET /holds?biblio_id={id}&amp;_match=exact</c> with Koha's paging turned off: every current hold of the title
    /// (rules 4 and 11). Without <c>_match=exact</c>, Koha would also return the holds of every title whose number
    /// contains this one, such as 866 for 86 (test Koha, 26.11, 2026-12-26).
    /// </summary>
    public async Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        using var request = Get($"holds?biblio_id={titleId}&_match=exact&_per_page=-1");
        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, ListHolds, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return KohaHoldJson.ReadHolds(answer) ?? throw KohaFailures.InvalidAnswer(logger, ListHolds, status);
    }

    /// <summary>
    /// An item object with a positive <c>item_id</c>, and <c>lost_status</c>, <c>withdrawn</c>, and
    /// <c>effective_not_for_loan_status</c> as whole numbers, as <c>GET /biblios/{biblio_id}/items</c>,
    /// <c>GET /items</c>, and <c>GET /biblios</c> with <c>x-koha-embed: items</c> return it; anything else is <c>null</c>.
    /// Koha sets the last field from the copy's own "not for loan" status and, when that is 0, from its item type (rule
    /// 3). Set aside reads a copy with the same rules (rule 11).
    /// </summary>
    internal static TitleCopy? ReadCopy(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || KohaHoldJson.PositiveNumber(item, "item_id") is not { } number
            || !ItemId.TryCreate(number, out var itemId)
            || WholeNumber(item, "lost_status") is not { } lost
            || WholeNumber(item, "withdrawn") is not { } withdrawn
            || WholeNumber(item, "effective_not_for_loan_status") is not { } notForLoan)
        {
            return null;
        }

        var checkedOut = item.TryGetProperty("checked_out_date", out var date) && date.ValueKind == JsonValueKind.String;
        return new TitleCopy(itemId, lost, withdrawn, notForLoan, checkedOut, KohaHoldJson.TextOrNull(item, "external_id"));
    }

    private HttpClient Client => httpClientFactory.CreateClient(KohaClientNames.Api);

    private HttpRequestMessage Get(string pathAndQuery)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, pathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private static int? WholeNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;
}
