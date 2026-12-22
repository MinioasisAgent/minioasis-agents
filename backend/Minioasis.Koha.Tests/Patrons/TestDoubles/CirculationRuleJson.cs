using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Patrons.TestDoubles;

/// <summary>
/// Entries of Koha's answer to <c>GET /circulation_rules?effective=false</c>, shaped as the test Koha (26.11,
/// 2026-12-04) sends them: every rule value is a string or <c>null</c>, and every rule kind is present.
/// </summary>
internal static class CirculationRuleJson
{
    /// <summary>
    /// The rules of a patron type for all libraries and all item types, with the values that koha-config.md
    /// records for <c>SPIKE</c>: 3, 21 days, 2, 14, 0.5, and a charge period of 1.
    /// </summary>
    public static JsonObject Entry(string code, string libraryId = "*", string itemTypeId = "*")
    {
        var entry = new JsonObject
        {
            ["article_request_fee"] = null,
            ["auto_renew"] = null,
            ["cap_fine_to_replacement_price"] = null,
            ["chargeperiod"] = "1",
            ["context"] = new JsonObject
            {
                ["item_type_id"] = itemTypeId,
                ["library_id"] = libraryId,
                ["patron_category_id"] = code,
            },
            ["fine"] = "0.5",
            ["hardduedate"] = null,
            ["holds_pickup_period"] = "3",
            ["issuelength"] = "21",
            ["lengthunit"] = "days",
            ["maxissueqty"] = "3",
            ["overduefinescap"] = null,
            ["patron_maxissueqty"] = null,
            ["renewalperiod"] = "14",
            ["renewalsallowed"] = "2",
            ["reservesallowed"] = "5",
        };
        return entry;
    }

    /// <summary>Koha's default rule, for all libraries, all categories, and all item types, as the test Koha holds it.</summary>
    public static JsonObject DefaultRule()
    {
        var entry = Entry("*");
        entry["maxissueqty"] = "50";
        entry["issuelength"] = "14";
        entry["renewalsallowed"] = "10";
        entry["fine"] = "0";
        entry["chargeperiod"] = "0";
        return entry;
    }

    public static string Array(params JsonNode?[] entries) => new JsonArray(entries).ToJsonString();
}
