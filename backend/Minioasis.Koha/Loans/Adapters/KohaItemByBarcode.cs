using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Json;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// Finds an item by its exact barcode with <c>listItems</c> in <c>contracts/items.openapi.json</c>, as checking out a
/// book (brief 007, rule 3) and renewing a loan by barcode (brief 021, rule 3) do (EX-001).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, which cannot send <c>x-koha-embed</c>
/// (<c>backend/nswag.json</c> excludes it).
/// </remarks>
internal static class KohaItemByBarcode
{
    /// <summary>
    /// <c>GET /items?external_id={barcode}&amp;_match=exact</c> with the bibliographic record embedded. Without
    /// <c>_match=exact</c>, Koha would match any part of a barcode. Returns the item, or <c>null</c> when no item has
    /// the barcode. A status other than 200, more than one item, or an item that cannot be read is a
    /// <see cref="KohaFailedException"/>, logged as a failure of <paramref name="operation"/>.
    /// </summary>
    public static async Task<KohaLoanItem?> FindAsync(
        HttpClient client,
        Uri apiBaseAddress,
        Barcode barcode,
        ILogger logger,
        string operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(apiBaseAddress);
        ArgumentNullException.ThrowIfNull(barcode);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(apiBaseAddress, $"items?external_id={Uri.EscapeDataString(barcode.Value)}&_match=exact"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "biblio");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, operation, status);
        }

        using var items = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (items?.RootElement is not { ValueKind: JsonValueKind.Array } list)
        {
            throw KohaFailures.InvalidAnswer(logger, operation, status);
        }

        return list.GetArrayLength() switch
        {
            0 => null,
            1 when KohaLoanJson.ReadItem(list[0]) is { } item => item,
            _ => throw KohaFailures.InvalidAnswer(logger, operation, status),
        };
    }
}
