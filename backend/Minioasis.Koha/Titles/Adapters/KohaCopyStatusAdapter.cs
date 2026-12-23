using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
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
/// Reads a copy's status among the title's items (<c>getBiblioItems</c>), sets the item's <c>lost_status</c> (brief 031,
/// part 3, rules 2 to 4) or its <c>withdrawn</c> (brief 055, part 3, rules 1 to 3) with <c>updateBiblioItem</c>, and
/// translates Koha's answers (ER-010). Each write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because the generated <c>getBiblioItems</c> cannot send
/// <c>x-koha-embed</c>, and because the generated <c>updateBiblioItem</c> would send every property of its item type.
/// The paths, methods, and fields come from <c>getBiblioItems</c> and <c>updateBiblioItem</c> in
/// <c>contracts/biblios.openapi.json</c> (EX-001). Koha's <c>lost_status</c> 1 makes the status <c>["lost"]</c> and sets
/// <c>lost_date</c>, and 0 clears both; a write with only <c>lost_status</c> keeps every other value of the item
/// (test Koha, 26.11, 2026-12-13; brief 031, decision 2). Koha's <c>withdrawn</c> behaves in the same way: 1 adds
/// <c>withdrawn</c> to the status and sets <c>withdrawn_date</c>, and 0 clears both (test Koha, 26.11, 2026-12-23;
/// brief 055, decision 1).
/// </remarks>
internal sealed class KohaCopyStatusAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCopyStatusAdapter> logger) : ICopyStatusGateway
{
    private const string Json = "application/json";

    public async Task<IReadOnlyList<string>?> ReadCopyStatusAsync(
        TitleId titleId,
        ItemId copyId,
        CancellationToken cancellationToken)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items?_per_page=-1");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "_status");

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 200)
        {
            return ReadStatus(answer, copyId, out var copyStatus)
                ? copyStatus
                : throw KohaFailures.InvalidAnswer(logger, Operation("getBiblioItems", titleId, copyId), status);
        }

        // Brief 001, part 3: a 404 is "not found" only when its body has error_code not_found.
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? null
            : throw KohaFailures.Status(logger, Operation("getBiblioItems", titleId, copyId), status);
    }

    public Task<bool> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken) =>
        UpdateItemAsync(titleId, copyId, new JsonObject { ["lost_status"] = lost ? 1 : 0 }, cancellationToken);

    public Task<bool> SetCopyWithdrawnAsync(TitleId titleId, ItemId copyId, bool withdrawn, CancellationToken cancellationToken) =>
        UpdateItemAsync(titleId, copyId, new JsonObject { ["withdrawn"] = withdrawn ? 1 : 0 }, cancellationToken);

    /// <summary>
    /// Sends <paramref name="body"/> to the item in one <c>updateBiblioItem</c> request. Returns <c>false</c> when the
    /// title has no such item.
    /// </summary>
    private async Task<bool> UpdateItemAsync(
        TitleId titleId,
        ItemId copyId,
        JsonObject body,
        CancellationToken cancellationToken)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items/{copyId.Value}");
        using var content = new StringContent(body.ToJsonString(), new MediaTypeHeaderValue(Json));
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = content,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        // Koha's 404 on the write means that the title has no such item, because Koha checks that the item belongs to
        // the title (brief 031, rule 4; brief 055, rule 3).
        return status switch
        {
            200 => true,
            404 => false,
            _ => throw KohaFailures.Status(logger, Operation("updateBiblioItem", titleId, copyId), status),
        };
    }

    /// <summary>
    /// Reads a JSON array of items, each an object with a positive <c>item_id</c>. The copy's status is the
    /// <c>_status</c> of the item with the copy's number, read as <see cref="KohaTitleJson.ReadStatus"/> reads it, or
    /// <c>null</c> when the title has no such item. Returns false when the answer cannot be read.
    /// </summary>
    private static bool ReadStatus(JsonDocument? answer, ItemId copyId, out List<string>? copyStatus)
    {
        copyStatus = null;
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            return false;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("item_id", out var itemId)
                || itemId.ValueKind != JsonValueKind.Number
                || !itemId.TryGetInt32(out var id)
                || id <= 0)
            {
                return false;
            }

            if (id == copyId.Value)
            {
                copyStatus = KohaTitleJson.ReadStatus(item);
                return copyStatus is not null;
            }
        }

        return true;
    }

    private static string Operation(string kohaOperation, TitleId titleId, ItemId copyId) =>
        $"{kohaOperation} in titles.copy_status for title {titleId}, copy {copyId}";
}
