using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Patrons.Mappers;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Mappers;

/// <summary>
/// How the entries of <c>GET /circulation_rules</c> are read for the list of patron types (brief 004, part 3,
/// "How the rules are read for the list"; behaviors 1, 2, and 3).
/// </summary>
public sealed class KohaCirculationRuleLimitsMapperTests
{
    [Fact]
    public void Reads_the_five_limits_of_each_patron_type_from_its_entry_for_all_libraries_and_item_types()
    {
        var limits = Map(CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE"), CirculationRuleJson.Entry("GOLD")));

        Assert.Equal(new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3), limits["SPIKE"]);
        Assert.Equal(new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3), limits["GOLD"]);
        Assert.Equal(2, limits.Count);
    }

    [Fact]
    public void Ignores_the_default_rule_and_every_entry_for_a_single_library_or_item_type()
    {
        var singleLibrary = CirculationRuleJson.Entry("GOLD", libraryId: "MAIN");
        var singleItemType = CirculationRuleJson.Entry("GOLD", itemTypeId: "BOOK");
        var allCategoriesOfOneLibrary = CirculationRuleJson.Entry("*", libraryId: "MAIN");

        var limits = Map(CirculationRuleJson.Array(
            CirculationRuleJson.DefaultRule(),
            singleLibrary,
            singleItemType,
            allCategoriesOfOneLibrary,
            CirculationRuleJson.Entry("SPIKE")));

        Assert.Equal(["SPIKE"], limits.Keys);
    }

    [Fact]
    public void A_patron_type_without_an_entry_has_no_key()
    {
        var limits = Map(CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE", libraryId: "MAIN")));

        Assert.Empty(limits);
    }

    [Fact]
    public void An_empty_list_has_no_limits()
    {
        Assert.Empty(Map("[]"));
    }

    [Fact]
    public void Matches_the_code_and_the_two_stars_with_regard_to_letter_case()
    {
        var limits = Map(CirculationRuleJson.Array(CirculationRuleJson.Entry("Spike")));

        Assert.True(limits.ContainsKey("Spike"));
        Assert.False(limits.ContainsKey("SPIKE"));
    }

    [Fact]
    public void Ignores_an_entry_whose_context_values_are_not_strings()
    {
        var numericCode = CirculationRuleJson.Entry("GOLD");
        numericCode["context"]!["patron_category_id"] = 5;
        var nullLibrary = CirculationRuleJson.Entry("GOLD");
        nullLibrary["context"]!["library_id"] = null;
        var missingItemType = CirculationRuleJson.Entry("GOLD");
        missingItemType["context"]!.AsObject().Remove("item_type_id");

        Assert.Empty(Map(CirculationRuleJson.Array(numericCode, nullLibrary, missingItemType)));
    }

    [Fact]
    public void Keeps_the_first_entry_when_koha_sends_two_for_one_patron_type()
    {
        var second = CirculationRuleJson.Entry("GOLD");
        second["maxissueqty"] = "9";

        var limits = Map(CirculationRuleJson.Array(CirculationRuleJson.Entry("GOLD"), second));

        Assert.Equal(3, limits["GOLD"].BookLimit);
    }

    public static TheoryData<string, JsonNode?, int?> WholeNumberValues => new()
    {
        { "the string 21", "21", 21 },
        { "the string 0", "0", 0 },
        { "nine digits", "999999999", 999999999 },
        { "leading zeros", "000000021", 21 },
        { "the number 3", 3, 3 },
        { "the number 0", 0, 0 },
        { "the number 3.0", JsonNode.Parse("3.0"), 3 },
        { "the number 999999999", 999999999, 999999999 },
        { "null", null, null },
        { "an empty string", "", null },
        { "abc", "abc", null },
        { "the string -1", "-1", null },
        { "the string 1.5", "1.5", null },
        { "ten digits", "1234567890", null },
        { "a space before", " 21", null },
        { "a plus sign", "+21", null },
        { "full-width digits", "２１", null },
        { "the number -1", -1, null },
        { "the number 1.5", 1.5, null },
        { "the number 1000000000", 1000000000, null },
        { "true", true, null },
        { "an object", new JsonObject(), null },
    };

    [Theory]
    [MemberData(nameof(WholeNumberValues))]
    public void Reads_each_whole_number_rule_as_part_3_says_and_keeps_the_other_limits(string name, JsonNode? value, int? expected)
    {
        foreach (var rule in new[] { "maxissueqty", "issuelength", "renewalsallowed", "renewalperiod" })
        {
            var entry = CirculationRuleJson.Entry("GOLD");
            entry[rule] = value?.DeepClone();

            var limits = Map(CirculationRuleJson.Array(entry))["GOLD"];

            var actual = new Dictionary<string, int?>
            {
                ["maxissueqty"] = limits.BookLimit,
                ["issuelength"] = limits.LoanDays,
                ["renewalsallowed"] = limits.Renewals,
                ["renewalperiod"] = limits.RenewalDays,
            };
            Assert.True(expected == actual[rule], $"{name} as {rule}: expected {expected}, got {actual[rule]}.");
            Assert.Equal(0.5m, limits.FinePerDay);
            Assert.All(actual.Where(pair => pair.Key != rule), pair => Assert.NotNull(pair.Value));
        }
    }

    public static TheoryData<string, JsonNode?, string?> FineValues => new()
    {
        { "the string 0.5", "0.5", "0.5" },
        { "the string 0.500000", "0.500000", "0.5" },
        { "the string 1", "1", "1" },
        { "the string 0", "0", "0" },
        { "the string .5", ".5", "0.5" },
        { "the string 5.", "5.", "5" },
        { "twelve characters", "123456789.12", "123456789.12" },
        { "the number 0.5", 0.5m, "0.5" },
        { "the number 2", 2, "2" },
        { "the number 0", 0, "0" },
        { "abc", "abc", null },
        { "a dot alone", ".", null },
        { "two dots", "1.2.3", null },
        { "an empty string", "", null },
        { "thirteen digits", "1234567890123", null },
        { "the string -1", "-1", null },
        { "a comma", "1,5", null },
        { "a space", " 0.5", null },
        { "the number -0.5", -0.5m, null },
        { "null", null, null },
        { "true", true, null },
    };

    [Theory]
    [MemberData(nameof(FineValues))]
    public void Reads_the_fine_as_part_3_says_and_keeps_the_other_limits(string name, JsonNode? value, string? expected)
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry["fine"] = value?.DeepClone();

        var limits = Map(CirculationRuleJson.Array(entry))["GOLD"];

        Assert.True(
            expected == limits.FinePerDay?.ToString(CultureInfo.InvariantCulture),
            $"{name}: expected {expected}, got {limits.FinePerDay}.");
        Assert.Equal((3, 21, 2, 14), (limits.BookLimit, limits.LoanDays, limits.Renewals, limits.RenewalDays));
    }

    public static TheoryData<string, JsonNode?> UnitsOtherThanDays => new()
    {
        { "hours", "hours" },
        { "Days", "Days" },
        { "null", null },
        { "a number", 1 },
    };

    [Theory]
    [MemberData(nameof(UnitsOtherThanDays))]
    public void Gives_no_loan_days_renewal_days_or_fine_when_the_unit_is_not_days(string name, JsonNode? unit)
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry["lengthunit"] = unit?.DeepClone();

        var limits = Map(CirculationRuleJson.Array(entry))["GOLD"];

        Assert.True(new StoredPatronTypeLimits(3, null, 2, null, null, 5, 3) == limits, $"{name}: got {limits}.");
    }

    [Fact]
    public void Gives_no_loan_days_renewal_days_or_fine_when_the_unit_is_missing_also_with_a_charge_period_of_1()
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry.Remove("lengthunit");
        entry["chargeperiod"] = 1;

        Assert.Equal(new StoredPatronTypeLimits(3, null, 2, null, null, 5, 3), Map(CirculationRuleJson.Array(entry))["GOLD"]);
    }

    public static TheoryData<string, JsonNode?> ChargePeriodsOtherThanOne => new()
    {
        { "the string 0", "0" },
        { "the string 7", "7" },
        { "the number 7", 7 },
        { "the string 01", "01" },
        { "null", null },
    };

    [Theory]
    [MemberData(nameof(ChargePeriodsOtherThanOne))]
    public void Gives_no_fine_when_the_charge_period_is_not_1(string name, JsonNode? chargePeriod)
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry["chargeperiod"] = chargePeriod?.DeepClone();

        var limits = Map(CirculationRuleJson.Array(entry))["GOLD"];

        Assert.True(new StoredPatronTypeLimits(3, 21, 2, 14, null, 5, 3) == limits, $"{name}: got {limits}.");
    }

    [Fact]
    public void Gives_no_fine_when_the_charge_period_is_missing()
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry.Remove("chargeperiod");

        Assert.Equal(new StoredPatronTypeLimits(3, 21, 2, 14, null, 5, 3), Map(CirculationRuleJson.Array(entry))["GOLD"]);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1.0")]
    public void Accepts_a_charge_period_of_1_as_a_number(string chargePeriod)
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry["chargeperiod"] = JsonNode.Parse(chargePeriod);

        Assert.Equal(0.5m, Map(CirculationRuleJson.Array(entry))["GOLD"].FinePerDay);
    }

    [Fact]
    public void Gives_null_for_a_limit_whose_rule_is_missing()
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry.Remove("maxissueqty");
        entry.Remove("fine");
        entry.Remove("holds_pickup_period");

        Assert.Equal(new StoredPatronTypeLimits(null, 21, 2, 14, null, 5, null), Map(CirculationRuleJson.Array(entry))["GOLD"]);
    }

    [Fact]
    public void Rule_023_10_reads_the_reservations_and_the_pickup_days_as_whole_numbers_and_null_as_not_set()
    {
        var entry = CirculationRuleJson.Entry("GOLD");
        entry["reservesallowed"] = "0";
        entry["holds_pickup_period"] = 99;
        var unset = CirculationRuleJson.Entry("SILVER");
        unset["reservesallowed"] = null;
        unset["holds_pickup_period"] = "";

        var limits = Map(CirculationRuleJson.Array(entry, unset));

        Assert.Equal((0, 99), (limits["GOLD"].ReservationsAllowed, limits["GOLD"].PickupDays));
        Assert.Equal((null, null), (limits["SILVER"].ReservationsAllowed, limits["SILVER"].PickupDays));
    }

    public static TheoryData<string, string> InvalidAnswers => new()
    {
        { "an object", """{"context":{}}""" },
        { "null", "null" },
        { "a string", "\"rules\"" },
        { "an entry that is a number", "[1]" },
        { "an entry that is a string", """["rule"]""" },
        { "an entry that is null", "[null]" },
        { "an entry that is an array", "[[]]" },
        { "an entry without context", """[{"maxissueqty":"3"}]""" },
        { "an entry whose context is null", """[{"context":null,"maxissueqty":"3"}]""" },
        { "an entry whose context is a string", """[{"context":"SPIKE","maxissueqty":"3"}]""" },
        { "an entry whose context is an array", """[{"context":[],"maxissueqty":"3"}]""" },
        { "an invalid entry after a valid one", $"[{CirculationRuleJson.Entry("GOLD").ToJsonString()},1]" },
        { "HTML", "<html>maintenance</html>" },
        { "truncated JSON", """[{"context":{"patron_category_id":"GOLD" """ },
        { "an empty body", "" },
    };

    [Theory]
    [MemberData(nameof(InvalidAnswers))]
    public void Refuses_an_answer_that_is_not_an_array_of_entries_with_a_context_object(string name, string body)
    {
        Assert.False(
            KohaCirculationRuleLimitsMapper.TryMap(Encoding.UTF8.GetBytes(body), out var limits),
            $"{name}: expected an invalid response.");
        Assert.Null(limits);
    }

    [Fact]
    public void Accepts_an_entry_whose_context_is_an_empty_object_and_ignores_it()
    {
        Assert.Empty(Map("""[{"context":{},"maxissueqty":"3"}]"""));
    }

    /// <summary>
    /// JSON string escapes that the JSON reader accepts but that hold an unpaired surrogate, so that .NET cannot read
    /// them as text.
    /// </summary>
    public static TheoryData<string> UnreadableTexts => [@"\ud800", @"GOLD\ud83d", @"\udc00GOLD", @"\ud83d\ud83d"];

    [Theory]
    [MemberData(nameof(UnreadableTexts))]
    public void Ignores_an_entry_whose_context_value_cannot_be_read_as_text(string unreadable)
    {
        foreach (var key in new[] { "patron_category_id", "library_id", "item_type_id" })
        {
            var entry = CirculationRuleJson.Entry("GOLD");
            entry["context"]![key] = Placeholder;

            var limits = Map(WithUnreadable(CirculationRuleJson.Array(entry, CirculationRuleJson.Entry("SPIKE")), unreadable));

            Assert.True(limits.Keys.SequenceEqual(["SPIKE"]), $"{key}: got {string.Join(", ", limits.Keys)}.");
        }
    }

    [Theory]
    [MemberData(nameof(UnreadableTexts))]
    public void Gives_null_for_a_limit_whose_rule_value_cannot_be_read_as_text_and_keeps_the_other_limits(string unreadable)
    {
        var expected = new Dictionary<string, StoredPatronTypeLimits>
        {
            ["maxissueqty"] = new(null, 21, 2, 14, 0.5m, 5, 3),
            ["issuelength"] = new(3, null, 2, 14, 0.5m, 5, 3),
            ["renewalsallowed"] = new(3, 21, null, 14, 0.5m, 5, 3),
            ["renewalperiod"] = new(3, 21, 2, null, 0.5m, 5, 3),
            ["fine"] = new(3, 21, 2, 14, null, 5, 3),
            ["lengthunit"] = new(3, null, 2, null, null, 5, 3),
            ["chargeperiod"] = new(3, 21, 2, 14, null, 5, 3),
            ["reservesallowed"] = new(3, 21, 2, 14, 0.5m, null, 3),
            ["holds_pickup_period"] = new(3, 21, 2, 14, 0.5m, 5, null),
        };

        foreach (var (rule, limits) in expected)
        {
            var entry = CirculationRuleJson.Entry("GOLD");
            entry[rule] = Placeholder;

            var actual = Map(WithUnreadable(CirculationRuleJson.Array(entry), unreadable))["GOLD"];

            Assert.True(limits == actual, $"{rule}: expected {limits}, got {actual}.");
        }
    }

    [Theory]
    [MemberData(nameof(UnreadableTexts))]
    public void Ignores_a_property_whose_name_cannot_be_read_as_text_in_an_entry_or_its_context(string unreadable)
    {
        var name = $"\"{unreadable}\"";
        var first = $$"""{{{name}}:"9","context":{{{name}}:"*","item_type_id":"*","library_id":"*","patron_category_id":"GOLD"},"maxissueqty":"3"}""";
        var last = $$"""{"context":{"item_type_id":"*","library_id":"*","patron_category_id":"SPIKE",{{name}}:"*"},"maxissueqty":"4",{{name}}:"9"}""";
        var missing = $$"""{"context":{"library_id":"*","patron_category_id":"OTHER",{{name}}:"*"},"maxissueqty":"5",{{name}}:"9"}""";

        var limits = Map($"[{first},{last},{missing}]");

        Assert.Equal(["GOLD", "SPIKE"], limits.Keys.Order(StringComparer.Ordinal));
        Assert.Equal((3, (int?)null), (limits["GOLD"].BookLimit, limits["GOLD"].LoanDays));
        Assert.Equal(4, limits["SPIKE"].BookLimit);
    }

    [Theory]
    [MemberData(nameof(UnreadableTexts))]
    public void Refuses_an_entry_whose_only_context_name_cannot_be_read_as_text(string unreadable)
    {
        var body = $$"""[{"{{unreadable}}":{"item_type_id":"*","library_id":"*","patron_category_id":"GOLD"},"maxissueqty":"3"}]""";

        Assert.False(KohaCirculationRuleLimitsMapper.TryMap(Encoding.UTF8.GetBytes(body), out var limits));
        Assert.Null(limits);
    }

    [Fact]
    public void Reads_an_answer_longer_than_several_blocks_of_16384_bytes()
    {
        var entries = Enumerable.Range(0, 300).Select(index => (JsonNode?)Padded(CirculationRuleJson.Entry($"C{index:000}"))).ToArray();
        entries[299]!["maxissueqty"] = "7";
        var json = CirculationRuleJson.Array(entries);

        var limits = Map(json);

        Assert.True(json.Length > 4 * 16_384);
        Assert.Equal(300, limits.Count);
        Assert.Equal(new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3), limits["C000"]);
        Assert.Equal(7, limits["C299"].BookLimit);
    }

    private const string Placeholder = "unreadable-placeholder";

    private static string WithUnreadable(string json, string unreadable) =>
        json.Replace($"\"{Placeholder}\"", $"\"{unreadable}\"", StringComparison.Ordinal);

    private static JsonObject Padded(JsonObject entry)
    {
        entry["note"] = new string('n', 300);
        return entry;
    }

    private static IReadOnlyDictionary<string, StoredPatronTypeLimits> Map(string json)
    {
        Assert.True(KohaCirculationRuleLimitsMapper.TryMap(Encoding.UTF8.GetBytes(json), out var limits));
        return limits;
    }
}
