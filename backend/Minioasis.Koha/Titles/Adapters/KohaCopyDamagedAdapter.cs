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
/// Reads whether a copy is damaged among the title's items (<c>getBiblioItems</c>), clears the item's
/// <c>damaged_status</c> (<c>updateBiblioItem</c>), and translates Koha's answers (brief 044, <c>markCopyRepaired</c>;
/// ER-010). The write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, as for marking a copy lost: the generated
/// <c>updateBiblioItem</c> would send every property of its item type. The paths, methods, and fields come from
/// <c>getBiblioItems</c> and <c>updateBiblioItem</c> in <c>contracts/biblios.openapi.json</c> (EX-001). A write with
/// only <c>damaged_status</c> 0 sets <c>damaged_date</c> to <c>null</c> and keeps every other value of the item (test
/// Koha, 26.11, 2026-12-19; brief 044, decision 1).
/// </remarks>
internal sealed class KohaCopyDamagedAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCopyDamagedAdapter> logger) : ICopyDamagedGateway
{
    private const string Json = "application/json";

    public async Task<bool?> IsCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items?_per_page=-1");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 200)
        {
            return ReadDamaged(answer, copyId, out var damaged)
                ? damaged
                : throw KohaFailures.InvalidAnswer(logger, Operation("getBiblioItems", titleId, copyId), status);
        }

        // Brief 001, part 3: a 404 is "not found" only when its body has error_code not_found.
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? null
            : throw KohaFailures.Status(logger, Operation("getBiblioItems", titleId, copyId), status);
    }

    public async Task<bool> ClearCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["damaged_status"] = 0 };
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
        // the title, as for marking a copy found (brief 031, rule 4).
        return status switch
        {
            200 => true,
            404 => false,
            _ => throw KohaFailures.Status(logger, Operation("updateBiblioItem", titleId, copyId), status),
        };
    }

    /// <summary>
    /// Reads a JSON array of items, each an object with a positive <c>item_id</c>. The copy is damaged when the item with
    /// the copy's number has a <c>damaged_status</c> other than 0, and <paramref name="damaged"/> is <c>null</c> when the
    /// title has no such item. Returns false when the answer cannot be read, also when that item's
    /// <c>damaged_status</c> is not a number.
    /// </summary>
    private static bool ReadDamaged(JsonDocument? answer, ItemId copyId, out bool? damaged)
    {
        damaged = null;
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
                if (!item.TryGetProperty("damaged_status", out var status) || status.ValueKind != JsonValueKind.Number)
                {
                    return false;
                }

                damaged = !(status.TryGetDecimal(out var value) && value == 0);
                return true;
            }
        }

        return true;
    }

    private static string Operation(string kohaOperation, TitleId titleId, ItemId copyId) =>
        $"{kohaOperation} in titles.mark_copy_repaired for title {titleId}, copy {copyId}";
}
