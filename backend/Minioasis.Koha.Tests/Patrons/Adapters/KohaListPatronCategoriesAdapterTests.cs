using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

public sealed class KohaListPatronCategoriesAdapterTests
{
    private const string TestKohaCategories = """
        [
          {"patron_category_id":"SPIKE","name":"Spike","category_type":"A","enrolment_fee":30,"enrolment_period":12,"default_privacy":"default","check_prev_checkout":"inherit"},
          {"patron_category_id":"TEST","name":"Test staff","category_type":"S","enrolment_fee":null,"enrolment_period":99},
          {"patron_category_id":"M3","name":"Patron 3","category_type":"A","enrolment_fee":12.5}
        ]
        """;

    [Fact]
    public async Task Behavior_003_13_returns_every_category_with_its_code_name_fee_and_whether_it_is_staff()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, TestKohaCategories)));

        var result = await ListAsync(host);

        Assert.Equal(
            [
                new PatronCategory("SPIKE", "Spike", 30m, IsStaff: false, MembershipMonths: 12),
                new PatronCategory("TEST", "Test staff", 0m, IsStaff: true, MembershipMonths: 99),
                new PatronCategory("M3", "Patron 3", 12.5m, IsStaff: false),
            ],
            result);
    }

    [Theory]
    [InlineData("12", 12)]
    [InlineData("12.0", 12)]
    [InlineData("1", 1)]
    [InlineData("120", 120)]
    [InlineData("null", null)]
    [InlineData("0", null)]
    [InlineData("1.5", null)]
    [InlineData("-1", null)]
    [InlineData("1e12", null)]
    [InlineData("1e400", null)]
    [InlineData("\"12\"", null)]
    [InlineData("\"abc\"", null)]
    [InlineData("true", null)]
    [InlineData("{}", null)]
    [InlineData("[12]", null)]
    public async Task Behavior_004_02_reads_the_membership_length_from_an_enrolment_period_that_is_a_whole_number_above_0(
        string enrolmentPeriod,
        int? expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            $$"""[{"patron_category_id":"A","category_type":"A","enrolment_period":{{enrolmentPeriod}}}]""")));

        var result = await ListAsync(host);

        Assert.Equal(expected, Assert.Single(result).MembershipMonths);
    }

    [Fact]
    public async Task Behavior_004_02_returns_the_list_when_one_enrolment_period_is_not_a_number()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """
            [
              {"patron_category_id":"A","name":"Odd","category_type":"A","enrolment_fee":5,"enrolment_period":"twelve"},
              {"patron_category_id":"B","name":"Gold","category_type":"A","enrolment_fee":30,"enrolment_period":12}
            ]
            """)));

        var result = await ListAsync(host);

        Assert.Equal(
            [
                new PatronCategory("A", "Odd", 5m, IsStaff: false, MembershipMonths: null),
                new PatronCategory("B", "Gold", 30m, IsStaff: false, MembershipMonths: 12),
            ],
            result);
    }

    /// <summary>
    /// The generated client reads the answer from a stream in blocks of 16384 bytes, so these values of
    /// <c>enrolment_period</c> that are not a usable number are each placed where a block begins, ends, or is cut.
    /// </summary>
    private static readonly Dictionary<string, string> OddEnrolmentPeriods = new()
    {
        ["null"] = "null",
        ["a string"] = "\"12\"",
        ["a string with an unpaired surrogate"] = "\"\\ud800\"",
        ["a bool"] = "true",
        ["a nested object"] = """{"a":[1,{"b":null}],"c":"x"}""",
        ["a nested array"] = """[12,[13],{"d":14}]""",
        ["1e400"] = "1e400",
        ["a string longer than a block"] = $"\"{new string('s', 40_000)}\"",
        ["an array longer than a block"] = $"[{string.Join(',', Enumerable.Range(0, 8_000))}]",
        ["an object longer than a block"] = $$"""{"x":[{{string.Join(',', Enumerable.Range(0, 8_000))}}]}""",
    };

    public static TheoryData<string, string> OddEnrolmentPeriodPlaces =>
        [.. OddEnrolmentPeriods.Keys.SelectMany(odd => new[] { "first", "across the end of the first block", "last" }.Select(place => (odd, place)))];

    [Theory]
    [MemberData(nameof(OddEnrolmentPeriodPlaces))]
    public async Task Behavior_004_02_returns_a_list_longer_than_several_blocks_with_null_for_the_one_odd_enrolment_period(
        string odd,
        string place)
    {
        const int Count = 60;
        var oddIndex = place switch
        {
            "first" => 0,
            "last" => Count - 1,
            _ => 15
        };
        var json = LongCategoryList(Count, oddIndex, OddEnrolmentPeriods[odd], acrossFirstBlockEnd: oddIndex == 15);
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ListAsync(host);

        Assert.True(json.Length > 3 * Block, $"The answer has only {json.Length} characters.");
        Assert.Equal(Count, result.Count);
        Assert.Null(result[oddIndex].MembershipMonths);
        Assert.All(result.Where((_, index) => index != oddIndex), entry => Assert.Equal(12, entry.MembershipMonths));
    }

    [Fact]
    public async Task Behavior_004_02_returns_a_list_of_17_categories_whose_first_enrolment_period_is_null()
    {
        var json = LongCategoryList(17, oddIndex: 0, oddValue: "null", acrossFirstBlockEnd: false);
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ListAsync(host);

        Assert.True(json.Length > Block);
        Assert.Null(result[0].MembershipMonths);
        Assert.Equal(12, result[16].MembershipMonths);
    }

    [Fact]
    public async Task Behavior_004_02_returns_a_list_whose_every_other_enrolment_period_is_odd_across_many_blocks()
    {
        var odd = OddEnrolmentPeriods.Values.ToArray();
        var entries = Enumerable.Range(0, 120).Select(index => CategoryJson(
            index,
            new string('n', 700),
            index % 2 == 0 ? "12" : odd[index / 2 % odd.Length]));
        var json = $"[{string.Join(',', entries)}]";
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ListAsync(host);

        Assert.Equal(120, result.Count);
        Assert.All(result.Select((entry, index) => (entry, index)), pair =>
            Assert.Equal(pair.index % 2 == 0 ? 12 : null, pair.entry.MembershipMonths));
    }

    [Theory]
    [InlineData("\"30\"")]
    [InlineData("true")]
    public async Task Still_reports_an_enrolment_fee_that_is_not_a_number_as_an_invalid_response(string fee)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            $$"""[{"patron_category_id":"A","category_type":"A","enrolment_fee":{{fee}},"enrolment_period":"x"}]""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Theory]
    [InlineData(""","no_issues_charge":50""", 50)]
    [InlineData(""","no_issues_charge":0""", 0)]
    [InlineData(""","no_issues_charge":null""", null)]
    [InlineData("", null)]
    public async Task Brief_030_rule_1_reads_the_deposit_from_the_checkout_charge_limit_and_none_as_null(string property, int? expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            $$"""[{"patron_category_id":"A","category_type":"A"{{property}}}]""")));

        var result = await ListAsync(host);

        Assert.Equal(expected, Assert.Single(result).Deposit);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("2.5")]
    public async Task Brief_030_reports_a_checkout_charge_limit_that_is_not_a_whole_amount_as_an_invalid_response(string limit)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            $$"""[{"patron_category_id":"A","category_type":"A","no_issues_charge":{{limit}}}]""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task Behavior_004_02_reads_a_missing_enrolment_period_as_no_membership_length()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"patron_category_id":"A","category_type":"A"}]""")));

        var result = await ListAsync(host);

        Assert.Null(Assert.Single(result).MembershipMonths);
    }

    [Fact]
    public async Task Behavior_003_13_asks_for_every_entry_with_per_page_minus_1_and_without_a_body()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await ListAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patron_categories?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Behavior_003_19_returns_an_empty_list_when_koha_holds_none()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        var result = await ListAsync(host);

        Assert.Empty(result);
    }

    [Theory]
    [InlineData("""{"patron_category_id":"A","category_type":"A","enrolment_fee":null}""")]
    [InlineData("""{"patron_category_id":"A","category_type":"A"}""")]
    [InlineData("""{"patron_category_id":"A","category_type":"A","enrolment_fee":0}""")]
    public async Task Behavior_003_20_returns_a_fee_that_is_null_missing_or_0_as_0(string entry)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, $"[{entry}]")));

        var result = await ListAsync(host);

        Assert.Equal(0m, Assert.Single(result).EnrolmentFee);
    }

    [Theory]
    [InlineData("""{"patron_category_id":"A","category_type":"A","name":null}""", null)]
    [InlineData("""{"patron_category_id":"A","category_type":"A"}""", null)]
    [InlineData("""{"patron_category_id":"A","category_type":"A","name":""}""", "")]
    public async Task Passes_on_a_name_that_is_missing_or_empty_for_application_to_replace(string entry, string? expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, $"[{entry}]")));

        var result = await ListAsync(host);

        Assert.Equal(expected, Assert.Single(result).Name);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> KohaAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), "koha.invalid_response" },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found","error_code":"not_found"}"""), "koha.invalid_response" },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html></html>", "text/html"), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_category_id":"A","category_type":"A"}"""), "koha.invalid_response" },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), "koha.invalid_response" },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), "koha.invalid_response" },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "entry without code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"name":"A","category_type":"A"}]"""), "koha.invalid_response" },
        { "entry with code null", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":null,"category_type":"A"}]"""), "koha.invalid_response" },
        { "entry with empty code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"","category_type":"A"}]"""), "koha.invalid_response" },
        { "entry with code number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":5,"category_type":"A"}]"""), "koha.invalid_response" },
        { "fee -1", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":"A","enrolment_fee":-1}]"""), "koha.invalid_response" },
        { "fee x", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":"A","enrolment_fee":"x"}]"""), "koha.invalid_response" },
        { "fee string 30", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":"A","enrolment_fee":"30"}]"""), "koha.invalid_response" },
        { "fee beyond decimal", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":"A","enrolment_fee":1e300}]"""), "koha.invalid_response" },
        { "category_type missing", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A"}]"""), "koha.invalid_response" },
        { "category_type null", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":null}]"""), "koha.invalid_response" },
        { "category_type number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":1}]"""), "koha.invalid_response" },
        { "code with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A\ud800","category_type":"A"}]"""), "koha.invalid_response" },
        { "name with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","name":"\udc00","category_type":"A"}]"""), "koha.invalid_response" },
        { "property name with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"A","category_type":"A","n\ud800ame":"x"}]"""), "koha.invalid_response" },
        { "name with invalid UTF-8", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.OK, """[{"patron_category_id":"A","name":"Ad#ult","category_type":"A"}]""", "#"), "koha.invalid_response" },
        { "500 that cannot be read", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"\ud800","e\ud800rror_code":"x"}"""), "koha.unavailable" },
        { "400 that cannot be read", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.BadRequest, """{"error":"#","error_code":"#"}""", "#"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Behavior_003_15_translates_each_failure_answer_of_koha(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<PatronCategory>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListPatronCategoriesGateway>()
            .ListPatronCategoriesAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    /// <summary>The size of the blocks in which the serializer reads a stream.</summary>
    private const int Block = 16_384;

    private static string CategoryJson(int index, string name, string enrolmentPeriod) =>
        $$"""{"patron_category_id":"C{{index:000}}","name":"{{name}}","category_type":"A","enrolment_fee":5,"enrolment_period":{{enrolmentPeriod}}}""";

    /// <summary>
    /// A list of categories of about 1000 bytes each, every one with an <c>enrolment_period</c> of 12 except the one at
    /// <paramref name="oddIndex"/>. With <paramref name="acrossFirstBlockEnd"/>, the name of the odd category is padded
    /// so that its <c>enrolment_period</c> begins before byte 16384 and ends after it. The JSON is ASCII, so each
    /// character is one byte.
    /// </summary>
    private static string LongCategoryList(int count, int oddIndex, string oddValue, bool acrossFirstBlockEnd)
    {
        var entries = Enumerable.Range(0, count).Select(index => CategoryJson(index, new string('n', 900), "12")).ToList();
        entries[oddIndex] = CategoryJson(oddIndex, new string('n', 900), oddValue);
        if (acrossFirstBlockEnd)
        {
            entries[oddIndex] = CategoryJson(oddIndex, string.Empty, oddValue);
            var unpadded = $"[{string.Join(',', entries)}]";
            var valueStart = unpadded.IndexOf($"\"C{oddIndex:000}\"", StringComparison.Ordinal);
            valueStart = unpadded.IndexOf("\"enrolment_period\":", valueStart, StringComparison.Ordinal) + "\"enrolment_period\":".Length;
            var padding = Block - Math.Min(oddValue.Length / 2, 2) - valueStart;
            Assert.True(padding >= 0);
            entries[oddIndex] = CategoryJson(oddIndex, new string('p', padding), oddValue);
        }

        var json = $"[{string.Join(',', entries)}]";
        if (acrossFirstBlockEnd)
        {
            var start = json.IndexOf("\"enrolment_period\":", json.IndexOf($"\"C{oddIndex:000}\"", StringComparison.Ordinal), StringComparison.Ordinal)
                + "\"enrolment_period\":".Length;
            Assert.True(start < Block && start + oddValue.Length > Block, $"The value runs from {start} to {start + oddValue.Length}.");
        }

        return json;
    }
}
