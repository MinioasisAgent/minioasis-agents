using Microsoft.Extensions.Logging;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.History.Adapters;
using Minioasis.Koha.Tests.History.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.History.Adapters;

public sealed class KohaHistoryAdapterTests
{
    private static readonly DateTimeOffset StartOfDay = new(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(8));
    private static readonly DateTimeOffset StartOfNextDay = new(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public async Task Asks_for_one_page_of_the_newest_rows_of_every_event_with_kohas_count()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([], HistoryOrder.NewestFirst, null, null), Page(3, 25));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/action_logs", request.Uri.AbsolutePath);
        Assert.Equal(("-action_id", "3", "25"), (Parameter(request, "_order_by"), Parameter(request, "_page"), Parameter(request, "_per_page")));
        Assert.Equal(["application/json"], request.Headers.GetValues("Accept"));
        Assert.Null(request.Body);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [
                      { "module": "CIRCULATION", "action": "ISSUE" },
                      { "module": "CIRCULATION", "action": "RETURN" },
                      { "module": "CIRCULATION", "action": "RENEWAL" },
                      { "module": "CATALOGUING", "action": "ADD", "info": { "-like": "biblio%" } },
                      { "module": "CATALOGUING", "action": "ADD", "info": "item" },
                      { "module": "CATALOGUING", "action": "MODIFY", "info": { "-like": "item%" }, "diff": { "-like": "%\"itemlost\"%" } },
                      { "module": "CATALOGUING", "action": "MODIFY", "info": { "-like": "item%" },
                        "diff": [ "-and", { "-like": "%\"withdrawn\":{%" }, { "-not_like": "%\"itemlost\"%" } ] },
                      { "module": "CATALOGUING", "action": "DELETE", "info": "item" },
                      { "module": "CATALOGUING", "action": "DELETE", "info": { "-like": "biblio%" } } ] } ] }
                    """),
                JsonNode.Parse(Parameter(request, "q")!)),
            Parameter(request, "q"));
    }

    [Fact]
    public async Task Rule_034_2_sends_the_dates_as_rfc_3339_date_times_with_their_offset()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([HistoryEventFilter.Returned], HistoryOrder.NewestFirst, StartOfDay, StartOfNextDay));

        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [ { "module": "CIRCULATION", "action": "RETURN" } ] },
                                { "timestamp": { ">=": "2026-12-01T00:00:00+08:00", "<": "2026-12-14T00:00:00+08:00" } } ] }
                    """),
                JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)));
    }

    [Fact]
    public async Task Rule_034_2_one_date_alone_sends_one_bound()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([HistoryEventFilter.LostOrFound], HistoryOrder.NewestFirst, null, StartOfNextDay));

        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [ { "module": "CATALOGUING", "action": "MODIFY", "info": { "-like": "item%" }, "diff": { "-like": "%\"itemlost\"%" } } ] },
                                { "timestamp": { "<": "2026-12-14T00:00:00+08:00" } } ] }
                    """),
                JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)));
    }

    [Fact]
    public async Task Part_035_3_joins_the_rows_of_the_chosen_events_with_or()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([HistoryEventFilter.CheckedOut, HistoryEventFilter.Returned], HistoryOrder.NewestFirst, null, null));

        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [ { "module": "CIRCULATION", "action": "ISSUE" },
                                           { "module": "CIRCULATION", "action": "RETURN" } ] } ] }
                    """),
                JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)));
    }

    [Fact]
    public async Task Rule_049_3_a_patron_adds_the_module_circulation_and_the_patrons_number_in_object_joined_with_and()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([HistoryEventFilter.TitleAdded, HistoryEventFilter.Returned], HistoryOrder.NewestFirst, StartOfDay, null, 51));

        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [ { "module": "CATALOGUING", "action": "ADD", "info": { "-like": "biblio%" } },
                                           { "module": "CIRCULATION", "action": "RETURN" } ] },
                                { "timestamp": { ">=": "2026-12-01T00:00:00+08:00" } },
                                { "module": "CIRCULATION", "object": 51 } ] }
                    """),
                JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)));
    }

    [Fact]
    public async Task Rule_053_5_copies_add_their_circulation_rows_and_their_item_rows_joined_with_and()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(
            host,
            new HistoryQuery([HistoryEventFilter.CheckedOut, HistoryEventFilter.CopyAdded], HistoryOrder.NewestFirst, StartOfDay, null, 51, [7, 279]));

        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "-or": [ { "module": "CIRCULATION", "action": "ISSUE" },
                                           { "module": "CATALOGUING", "action": "ADD", "info": "item" } ] },
                                { "timestamp": { ">=": "2026-12-01T00:00:00+08:00" } },
                                { "module": "CIRCULATION", "object": 51 },
                                { "-or": [
                                  { "module": "CIRCULATION", "action": [ "ISSUE", "RENEWAL" ],
                                    "info": { "-regexp": "\"itemnumber\" : (7|279)[[:space:]]*[,}]" } },
                                  { "module": "CIRCULATION", "action": "RETURN", "info": [ "7", "279" ] },
                                  { "module": "CATALOGUING", "info": { "-like": "item%" }, "object": [ 7, 279 ] } ] } ] }
                    """),
                JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)),
            Parameter(Assert.Single(host.Api.Requests), "q"));
    }

    [Theory]
    [InlineData("\n   \"issue\" : 54,\n   \"itemnumber\" : 279\n}\n", true)]
    [InlineData("\n   \"itemnumber\" : 7\n}\n", true)]
    [InlineData("\n   \"itemnumber\" : 279\n}", true)]
    [InlineData("\n   \"itemnumber\" : 2790\n}\n", false)]
    [InlineData("\n   \"itemnumber\" : 17\n}\n", false)]
    [InlineData("\n   \"itemnumber\" : 279,\n   \"issue\" : 54\n}\n", true)]
    [InlineData("\n   \"itemnumber\" : 7,\"issue\" : 54}", true)]
    [InlineData("\n   \"itemnumber\" : 70,\n   \"issue\" : 54\n}\n", false)]
    [InlineData("\n   \"itemnumber\" : 15,\n   \"issue\" : 7\n}\n", false)]
    [InlineData("\n   \"issue\" : 7,\n   \"itemnumber\" : 15\n}\n", false)]
    public void Rule_053_5_the_pattern_of_a_checkout_or_renewal_matches_only_the_copies_numbers(string info, bool matches)
    {
        var pattern = KohaHistoryAdapter.CirculationCopies([7, 279])["-regexp"]!.GetValue<string>();

        // MySQL and MariaDB read [[:space:]] as POSIX does; .NET needs \s instead.
        Assert.Equal(matches, System.Text.RegularExpressions.Regex.IsMatch("{" + info, pattern.Replace("[[:space:]]", "\\s", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Rule_053_2_finds_the_copies_whose_title_holds_every_word_and_whose_barcode_equals_the_one_given()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"item_id":7,"biblio_id":42,"external_id":"B7","biblio":{"title":"Harry Potter"}},{"item_id":9,"biblio_id":42}]""")));

        var found = await FindCopiesAsync(host, ["harry", "Chamber"], "b7");

        Assert.Equal([7, 9], found);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal(["application/json"], request.Headers.GetValues("Accept"));
        Assert.Equal(["biblio"], request.Headers.GetValues("x-koha-embed"));
        Assert.Equal(("1", "51"), (Parameter(request, "_page"), Parameter(request, "_per_page")));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "biblio.title": { "-like": "%harry%" } },
                                { "biblio.title": { "-like": "%Chamber%" } },
                                { "external_id": "b7" } ] }
                    """),
                JsonNode.Parse(Parameter(request, "q")!)),
            Parameter(request, "q"));
    }

    [Fact]
    public async Task Rule_053_2_a_title_alone_and_a_barcode_alone_each_set_only_their_condition()
    {
        using var titleHost = new KohaTestHost(api: Answer(() => KohaActionLogs.Records()));
        using var barcodeHost = new KohaTestHost(api: Answer(() => KohaActionLogs.Records()));

        var byTitle = await FindCopiesAsync(titleHost, ["100%_\\x"], null);
        var byBarcode = await FindCopiesAsync(barcodeHost, [], "B7");

        Assert.Empty(byTitle);
        Assert.Empty(byBarcode);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "-and": [ { "biblio.title": { "-like": "%100\\%\\_\\\\x%" } } ] }"""),
            JsonNode.Parse(Parameter(Assert.Single(titleHost.Api.Requests), "q")!)));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "-and": [ { "external_id": "B7" } ] }"""),
            JsonNode.Parse(Parameter(Assert.Single(barcodeHost.Api.Requests), "q")!)));
    }

    [Theory]
    [InlineData("not an array", "{}")]
    [InlineData("a copy that is not an object", "[7]")]
    [InlineData("a copy without a number", """[{"biblio_id":42}]""")]
    public async Task Rule_053_2_an_answer_about_the_copies_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindCopiesAsync(host, ["harry"], null));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Each_failed_answer_about_the_copies_is_translated_as_in_brief_001_and_no_log_line_holds_the_texts(
        HttpStatusCode status,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindCopiesAsync(host, ["Zebrafish"], "QX-9917"));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("listItems", logged.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(
            host.Logs.Entries,
            entry => entry.Message.Contains("Zebrafish", StringComparison.Ordinal) || entry.Message.Contains("QX-9917", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_035_2_oldest_first_asks_for_the_same_rows_and_page_in_the_opposite_order()
    {
        using var newest = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));
        using var oldest = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));
        IReadOnlyList<HistoryEventFilter> events = [HistoryEventFilter.Renewed, HistoryEventFilter.LostOrFound];

        await ReadLogAsync(newest, new HistoryQuery(events, HistoryOrder.NewestFirst, StartOfDay, StartOfNextDay), Page(2, 30));
        await ReadLogAsync(oldest, new HistoryQuery(events, HistoryOrder.OldestFirst, StartOfDay, StartOfNextDay), Page(2, 30));

        var newestRequest = Assert.Single(newest.Api.Requests);
        var oldestRequest = Assert.Single(oldest.Api.Requests);
        Assert.Equal("-action_id", Parameter(newestRequest, "_order_by"));
        Assert.Equal("+action_id", Parameter(oldestRequest, "_order_by"));
        Assert.Contains("_order_by=%2Baction_id", oldestRequest.Uri.Query, StringComparison.Ordinal);
        Assert.Equal(
            (Parameter(newestRequest, "q"), Parameter(newestRequest, "_page"), Parameter(newestRequest, "_per_page")),
            (Parameter(oldestRequest, "q"), Parameter(oldestRequest, "_page"), Parameter(oldestRequest, "_per_page")));
    }

    [Fact]
    public async Task Rule_034_3_reads_each_kind_of_row_as_its_event_in_kohas_order_with_kohas_total()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows(
            "1248",
            KohaActionLogs.Issue(197, 279, "2026-12-14T00:08:00+08:00"),
            KohaActionLogs.Return(197, 279),
            KohaActionLogs.Renewal(125, 178),
            KohaActionLogs.TitleAdded(294),
            KohaActionLogs.CopyAdded(282),
            KohaActionLogs.LostStatusChanged(245, "1"),
            KohaActionLogs.LostStatusChanged(245, "0"),
            KohaActionLogs.CopyRemoved(282, "\"CHK033-0001\"", "\"294\""),
            KohaActionLogs.TitleRemoved(294, """[{"005":"20261213161850.0"},{"245":{"subfields":[{"a":"Old Atlas"},{"b":"maps"}],"ind2":"0","ind1":"1"}}]"""))));

        var result = await ReadLogAsync(host);

        Assert.Equal(1248, result.Total);
        var at = DateTimeOffset.Parse(KohaActionLogs.At, CultureInfo.InvariantCulture);
        Assert.Equal(
            [
                new LoggedEvent(at, HistoryEventKind.CheckedOut, CopyNumber: 279, PatronNumber: 197),
                new LoggedEvent(at, HistoryEventKind.Returned, CopyNumber: 279, PatronNumber: 197),
                new LoggedEvent(at, HistoryEventKind.Renewed, CopyNumber: 178, PatronNumber: 125),
                new LoggedEvent(at, HistoryEventKind.TitleAdded, TitleNumber: 294),
                new LoggedEvent(at, HistoryEventKind.CopyAdded, CopyNumber: 282),
                new LoggedEvent(at, HistoryEventKind.MarkedLost, CopyNumber: 245),
                new LoggedEvent(at, HistoryEventKind.MarkedFound, CopyNumber: 245),
                new LoggedEvent(at, HistoryEventKind.CopyRemoved, CopyNumber: 282, TitleNumber: 294, RemovedBarcode: "CHK033-0001"),
                new LoggedEvent(at, HistoryEventKind.TitleRemoved, RemovedTitle: "Old Atlas"),
            ],
            result.Entries);
        Assert.Equal(TimeSpan.FromHours(8), result.Entries[0].At.Offset);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("\"3\"")]
    public async Task Rule_034_3_any_lost_status_above_0_is_marked_lost(string newValue)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("1", KohaActionLogs.LostStatusChanged(245, newValue))));

        var result = await ReadLogAsync(host);

        Assert.Equal(HistoryEventKind.MarkedLost, Assert.Single(result.Entries).Kind);
    }

    [Theory]
    [InlineData("1", HistoryEventKind.Withdrawn)]
    [InlineData("\"2\"", HistoryEventKind.Withdrawn)]
    [InlineData("0", HistoryEventKind.PutBack)]
    [InlineData("\"0\"", HistoryEventKind.PutBack)]
    public async Task Rule_055_4_a_withdrawn_value_above_0_is_withdrawn_and_0_is_put_back(string newValue, HistoryEventKind expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("1", KohaActionLogs.WithdrawnChanged(245, newValue))));

        var result = await ReadLogAsync(host);

        var at = DateTimeOffset.Parse(KohaActionLogs.At, CultureInfo.InvariantCulture);
        Assert.Equal(new LoggedEvent(at, expected, CopyNumber: 245), Assert.Single(result.Entries));
    }

    [Theory]
    [InlineData("""{"D":{"withdrawn":{"O":0,"N":1},"withdrawn_on":{"O":null,"N":"2026-12-23 12:00:00"}}}""", true)]
    [InlineData("""{"D":{"withdrawn_on":{"O":"2026-12-23 12:00:00","N":null},"withdrawn":{"O":1,"N":0}}}""", true)]
    [InlineData("""{"D":{"itemcallnumber":{"O":"055 CHK","N":"Withdrawn"},"cn_sort":{"O":"055_CHK","N":"WITHDRAWN"}}}""", false)]
    [InlineData("""{"D":{"itemcallnumber":{"O":"withdrawn","N":"055 CHK"}}}""", false)]
    [InlineData("""{"D":{"itemlost":{"O":0,"N":1},"withdrawn":{"O":0,"N":1}}}""", false)]
    public async Task Rule_055_4_asks_for_changes_of_the_column_withdrawn_and_not_for_a_shelf_mark_withdrawn(string diff, bool matches)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("0")));

        await ReadLogAsync(host, new HistoryQuery([HistoryEventFilter.WithdrawnOrPutBack], HistoryOrder.NewestFirst, null, null));

        var query = JsonNode.Parse(Parameter(Assert.Single(host.Api.Requests), "q")!)!;
        var condition = query["-and"]![0]!["-or"]![0]!["diff"]!;
        Assert.Equal(
            matches,
            IsLike(diff, condition[1]!["-like"]!.GetValue<string>()) && !IsLike(diff, condition[2]!["-not_like"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData("""{"D":{"itemlost":{"O":0,"N":1},"withdrawn":{"O":1,"N":0}}}""", HistoryEventKind.MarkedLost)]
    [InlineData("""{"D":{"withdrawn":{"O":0,"N":1},"itemlost":{"O":1,"N":0}}}""", HistoryEventKind.MarkedFound)]
    public async Task Rule_055_4_a_row_that_also_changes_the_lost_status_stays_marked_lost_or_found(string diff, HistoryEventKind expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows("1", KohaActionLogs.Row("CATALOGUING", "MODIFY", 245, "item $VAR1", diff))));

        var result = await ReadLogAsync(host);

        Assert.Equal(expected, Assert.Single(result.Entries).Kind);
    }

    [Fact]
    public async Task Rule_034_4_a_removal_whose_diff_cannot_be_read_has_no_barcode_title_or_title_number()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows(
            "4",
            KohaActionLogs.Row("CATALOGUING", "DELETE", 282, "item", "not JSON"),
            KohaActionLogs.CopyRemoved(283, "null", "null"),
            KohaActionLogs.Row("CATALOGUING", "DELETE", 294, "biblio", null),
            KohaActionLogs.TitleRemoved(295, """[{"245":{"subfields":[{"b":"no a"}]}}]"""))));

        var result = await ReadLogAsync(host);

        Assert.Equal(
            [(null, null, null), (null, null, null), (null, null, null), (null, null, null)],
            result.Entries.Select(entry => (entry.TitleNumber, entry.RemovedBarcode, entry.RemovedTitle)));
        Assert.Equal([HistoryEventKind.CopyRemoved, HistoryEventKind.CopyRemoved, HistoryEventKind.TitleRemoved, HistoryEventKind.TitleRemoved], result.Entries.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task A_circulation_row_whose_copy_or_patron_cannot_be_read_keeps_the_event_without_them()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Rows(
            "2",
            KohaActionLogs.Row("CIRCULATION", "ISSUE", null, "{}", null),
            KohaActionLogs.Row("CIRCULATION", "RETURN", 197, "not a number", null))));

        var result = await ReadLogAsync(host);

        Assert.Equal(
            [(HistoryEventKind.CheckedOut, null, null), (HistoryEventKind.Returned, null, 197)],
            result.Entries.Select(entry => (entry.Kind, entry.CopyNumber, entry.PatronNumber)));
    }

    public static TheoryData<string, Func<HttpResponseMessage>> UnusableLogs => new()
    {
        { "not an array", () => KohaResponses.Json(HttpStatusCode.OK, "{}") },
        { "not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html>") },
        { "a row that is not an object", () => KohaResponses.Json(HttpStatusCode.OK, "[1]") },
        { "a row of another module", () => KohaActionLogs.Rows("1", KohaActionLogs.Row("MEMBERS", "MODIFY", 1, "{}", null)) },
        { "an item change without a lost status or a withdrawn status", () => KohaActionLogs.Rows("1", KohaActionLogs.Row("CATALOGUING", "MODIFY", 1, "item", """{"D":{"timestamp":{"N":"x"}}}""")) },
        { "a lost status that is not a number", () => KohaActionLogs.Rows("1", KohaActionLogs.LostStatusChanged(1, "null")) },
        { "a withdrawn status that is not a number", () => KohaActionLogs.Rows("1", KohaActionLogs.WithdrawnChanged(1, "null")) },
        { "a timestamp without an offset", () => KohaActionLogs.Rows("1", KohaActionLogs.Return(1, 2, "2026-12-14 00:08:00")) },
        { "no total", () => KohaActionLogs.Rows(null) },
        { "a total that is not a number", () => KohaActionLogs.Rows("many") },
        { "a total below the rows", () => KohaActionLogs.Rows("0", KohaActionLogs.Return(1, 2)) },
    };

    [Theory]
    [MemberData(nameof(UnusableLogs))]
    public async Task Rule_034_3_an_answer_that_cannot_be_used_is_an_invalid_response(string name, Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReadLogAsync(host));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Each_failed_answer_to_the_log_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReadLogAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
        Assert.Contains("listActionLogs", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reads_the_copies_by_their_numbers_on_one_page()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Records(
            new Dictionary<string, object?> { ["item_id"] = 7, ["biblio_id"] = 42, ["external_id"] = "B7", ["timestamp"] = "2026-12-13T10:00:00+08:00" },
            new Dictionary<string, object?> { ["item_id"] = 8, ["biblio_id"] = 43, ["external_id"] = "" })));

        var result = await host.Resolve<IHistoryGateway>().ReadCopiesAsync([7, 8, 9], TestContext.Current.CancellationToken);

        Assert.Equal([new HistoryCopy(7, "B7", 42), new HistoryCopy(8, null, 43)], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal(("""{"item_id":[7,8,9]}""", "1", "3"), (Parameter(request, "q"), Parameter(request, "_page"), Parameter(request, "_per_page")));
    }

    [Fact]
    public async Task Reads_the_titles_by_their_numbers_as_json()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Records(
            new Dictionary<string, object?> { ["biblio_id"] = 42, ["title"] = "The Little Prince", ["author"] = "Saint-Exupéry" },
            new Dictionary<string, object?> { ["biblio_id"] = 43, ["title"] = null })));

        var result = await host.Resolve<IHistoryGateway>().ReadTitlesAsync([42, 43], TestContext.Current.CancellationToken);

        Assert.Equal([new HistoryTitle(42, "The Little Prince"), new HistoryTitle(43, null)], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/biblios", request.Uri.AbsolutePath);
        Assert.Equal(["application/json"], request.Headers.GetValues("Accept"));
        Assert.Equal(("""{"biblio_id":[42,43]}""", "2"), (Parameter(request, "q"), Parameter(request, "_per_page")));
    }

    [Fact]
    public async Task Reads_the_patrons_by_their_numbers_with_their_card_numbers_and_names()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Records(
            new Dictionary<string, object?> { ["patron_id"] = 51, ["cardnumber"] = "123", ["firstname"] = "Mei Ling", ["surname"] = "Tan", ["email"] = "x@example.com" })));

        var result = await host.Resolve<IHistoryGateway>().ReadPatronsAsync([51], TestContext.Current.CancellationToken);

        Assert.Equal([new HistoryPerson(51, "123", "Mei Ling", "Tan")], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(("""{"patron_id":[51]}""", "1"), (Parameter(request, "q"), Parameter(request, "_per_page")));
    }

    [Fact]
    public async Task Rule_049_2_finds_the_patron_whose_card_number_equals_the_one_given()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Records(
            new Dictionary<string, object?> { ["patron_id"] = 51, ["cardnumber"] = "123", ["firstname"] = "Mei Ling", ["surname"] = "Tan" })));

        var found = await host.Resolve<IHistoryGateway>().FindPatronAsync("123", TestContext.Current.CancellationToken);

        Assert.Equal(51, found);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(["application/json"], request.Headers.GetValues("Accept"));
        Assert.Equal(("""{"me.cardnumber":"123"}""", "1", "1"), (Parameter(request, "q"), Parameter(request, "_page"), Parameter(request, "_per_page")));
    }

    [Fact]
    public async Task Rule_049_2_no_patron_with_the_card_number_is_null()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaActionLogs.Records()));

        var found = await host.Resolve<IHistoryGateway>().FindPatronAsync("124", TestContext.Current.CancellationToken);

        Assert.Null(found);
    }

    [Theory]
    [InlineData("not an array", "{}")]
    [InlineData("a patron that is not an object", "[51]")]
    [InlineData("a patron without a number", """[{"cardnumber":"123"}]""")]
    public async Task Rule_049_2_an_answer_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => host.Resolve<IHistoryGateway>().FindPatronAsync("123", TestContext.Current.CancellationToken));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Each_failed_answer_to_the_patron_of_a_card_number_is_translated_as_in_brief_001_and_no_log_line_holds_the_card_number(
        HttpStatusCode status,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => host.Resolve<IHistoryGateway>().FindPatronAsync("98712", TestContext.Current.CancellationToken));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("listPatrons", logged.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Message.Contains("98712", StringComparison.Ordinal));
    }

    public static TheoryData<string, string> UnusableRecords => new()
    {
        { "not an array", "{}" },
        { "a record that is not an object", "[1]" },
        { "a copy without a number", """[{"biblio_id":42}]""" },
        { "a copy without a title number", """[{"item_id":7}]""" },
        { "a barcode that is a number", """[{"item_id":7,"biblio_id":42,"external_id":7}]""" },
    };

    [Theory]
    [MemberData(nameof(UnusableRecords))]
    public async Task A_record_answer_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IHistoryGateway>().ReadCopiesAsync([7], TestContext.Current.CancellationToken));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Each_failed_answer_to_a_record_read_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IHistoryGateway>().ReadPatronsAsync([51], TestContext.Current.CancellationToken));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("listPatrons", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_log_line_holds_a_patrons_name_or_card_number()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_id":51,"cardnumber":"9871","firstname":"Zhi Hao","surname":7}]""")));

        await Assert.ThrowsAsync<KohaFailedException>(
            () => host.Resolve<IHistoryGateway>().ReadPatronsAsync([51], TestContext.Current.CancellationToken));

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Message.Contains("9871", StringComparison.Ordinal) || entry.Message.Contains("Zhi Hao", StringComparison.Ordinal));
    }

    private static string? Parameter(RecordedRequest request, string name) =>
        System.Web.HttpUtility.ParseQueryString(request.Uri.Query)[name];

    /// <summary>SQL's <c>LIKE</c> with <c>%</c> alone, without regard to letter case, as Koha compares <c>diff</c>.</summary>
    private static bool IsLike(string text, string pattern) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            text,
            $"^{string.Join(".*", pattern.Split('%').Select(System.Text.RegularExpressions.Regex.Escape))}$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<int>> FindCopiesAsync(KohaTestHost host, IReadOnlyList<string> words, string? barcode) =>
        host.Resolve<IHistoryGateway>()
            .FindCopiesAsync(words, barcode, 51, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<ListedPage<LoggedEvent>> ReadLogAsync(KohaTestHost host, HistoryQuery? query = null, ListPage? page = null) =>
        host.Resolve<IHistoryGateway>()
            .ReadLogAsync(query ?? new HistoryQuery([], HistoryOrder.NewestFirst, null, null), page ?? Page(1, 20), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
