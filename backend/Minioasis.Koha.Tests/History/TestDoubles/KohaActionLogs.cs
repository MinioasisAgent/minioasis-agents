using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.History.TestDoubles;

/// <summary>
/// Rows of Koha's log, shaped as the test Koha (26.11) returned them to <c>listActionLogs</c> on 2026-12-13, shortened.
/// </summary>
internal static class KohaActionLogs
{
    public const string At = "2026-12-14T00:08:00+08:00";

    public static JsonObject Issue(int patronId, int itemId, string timestamp = At) =>
        Row("CIRCULATION", "ISSUE", patronId, $"{{\n   \"branchcode\" : \"TEST\",\n   \"confirmations\" : [],\n   \"forced\" : [],\n   \"issue\" : 54,\n   \"itemnumber\" : {itemId}\n}}\n", null, timestamp);

    public static JsonObject Return(int patronId, int itemId, string timestamp = At) =>
        Row("CIRCULATION", "RETURN", patronId, itemId.ToString(System.Globalization.CultureInfo.InvariantCulture), null, timestamp);

    public static JsonObject Renewal(int patronId, int itemId, string timestamp = At) =>
        Row("CIRCULATION", "RENEWAL", patronId, $"{{\n   \"confirmations\" : [],\n   \"forced\" : [],\n   \"issue\" : 26,\n   \"itemnumber\" : {itemId}\n}}\n", null, timestamp);

    public static JsonObject TitleAdded(int biblioId, string timestamp = At) =>
        Row("CATALOGUING", "ADD", biblioId, "biblio", """{"D":{"_marc":{"A":{"fields":[{"245":{"subfields":[{"a":"New"}]}}]}}}}""", timestamp);

    public static JsonObject CopyAdded(int itemId, string timestamp = At) =>
        Row("CATALOGUING", "ADD", itemId, "item", """{"D":{"barcode":{"A":"CHK033-0001"},"biblionumber":{"A":"294"}}}""", timestamp);

    public static JsonObject LostStatusChanged(int itemId, string newValue, string timestamp = At) =>
        Row("CATALOGUING", "MODIFY", itemId, "item $VAR1 = {\n          'barcode' => 'MOT1',\n", "{\"D\":{\"itemlost\":{\"O\":0,\"N\":" + newValue + "},\"timestamp\":{\"N\":\"2026-12-13 22:38:27\",\"O\":\"2026-12-13 22:38:26\"}}}", timestamp);

    /// <summary>A withdrawal or a putting back, as the test Koha (26.11) returned it on 2026-12-23, shortened.</summary>
    public static JsonObject WithdrawnChanged(int itemId, string newValue, string timestamp = At) =>
        Row("CATALOGUING", "MODIFY", itemId, "item $VAR1 = {\n          'barcode' => 'MOT1',\n", "{\"D\":{\"withdrawn\":{\"O\":0,\"N\":" + newValue + "},\"withdrawn_on\":{\"N\":\"2026-12-23 12:00:00\",\"O\":null}}}", timestamp);

    public static JsonObject CopyRemoved(int itemId, string barcode, string biblionumber, string timestamp = At) =>
        Row("CATALOGUING", "DELETE", itemId, "item", "{\"D\":{\"biblionumber\":{\"R\":" + biblionumber + "},\"itemlost\":{\"R\":\"0\"},\"barcode\":{\"R\":" + barcode + "},\"itemnumber\":{\"R\":\"282\"}}}", timestamp);

    public static JsonObject TitleRemoved(int biblioId, string fields, string timestamp = At) =>
        Row("CATALOGUING", "DELETE", biblioId, "biblio {\n   \"_marc\" : {}\n}\n", "{\"D\":{\"opac_suppressed\":{\"R\":\"0\"},\"_marc\":{\"R\":{\"leader\":\"00237nam a22001217a 4500\",\"fields\":" + fields + "}}}}", timestamp);

    public static JsonObject Row(string module, string action, int? objectId, string? info, string? diff, string timestamp = At) =>
        new()
        {
            ["action"] = action,
            ["action_id"] = 1936,
            ["diff"] = diff,
            ["info"] = info,
            ["interface"] = "api",
            ["module"] = module,
            ["object"] = objectId,
            ["script"] = null,
            ["timestamp"] = timestamp,
            ["trace"] = null,
            ["user"] = 1,
        };

    public static HttpResponseMessage Rows(string? total, params JsonObject[] rows)
    {
        var response = KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. rows]).ToJsonString());
        if (total is not null)
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    public static HttpResponseMessage Records(params object[] records) =>
        KohaResponses.Json(HttpStatusCode.OK, JsonSerializer.Serialize(records));
}
