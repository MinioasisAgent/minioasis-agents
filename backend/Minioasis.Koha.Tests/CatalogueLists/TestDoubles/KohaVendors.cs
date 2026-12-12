using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.CatalogueLists.TestDoubles;

/// <summary>
/// Koha's vendors and its answers about them, shaped as the official contract's <c>vendor</c> schema describes them.
/// </summary>
internal static class KohaVendors
{
    public static JsonObject Vendor(int id, string name, string? type) =>
        new()
        {
            ["id"] = id,
            ["name"] = name,
            ["type"] = type,
            ["active"] = true,
            ["address1"] = null,
            ["accountnumber"] = null,
            ["list_currency"] = null,
            ["invoice_currency"] = null,
            ["gst"] = false,
            ["list_includes_gst"] = false,
            ["invoice_includes_gst"] = false,
            ["tax_rate"] = null,
            ["discount"] = null,
            ["deliverytime"] = null,
            ["notes"] = null,
        };

    /// <summary>A 200 answer of <c>listVendors</c> with the vendors and, unless it is <c>null</c>, <c>X-Total-Count</c>.</summary>
    public static HttpResponseMessage Page(string? total, params JsonObject[] vendors)
    {
        var response = KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. vendors]).ToJsonString());
        if (total is not null)
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    public static HttpResponseMessage One(JsonObject vendor, HttpStatusCode status = HttpStatusCode.OK) =>
        KohaResponses.Json(status, vendor.ToJsonString());

    public static HttpResponseMessage NotFound() =>
        KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Vendor not found","error_code":"not_found"}""");

    public static CatalogueEntryId Id(string value) =>
        CatalogueEntryId.TryCreate(value, out var entryId) ? entryId : throw new ArgumentOutOfRangeException(nameof(value));

    public static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());
}
