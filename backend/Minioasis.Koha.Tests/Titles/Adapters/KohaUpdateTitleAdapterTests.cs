using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaUpdateTitleAdapterTests
{
    /// <summary>A record catalogued elsewhere, with fields and subfields that Minioasis does not manage.</summary>
    private const string MigratedRecord = """
        {"leader":"00301nam a22001457a 4500","fields":[
          {"001":"42"},
          {"005":"20261209161721.0"},
          {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"},{"q":"paperback"},{"c":"NT$300"}]}},
          {"041":{"ind1":"0","ind2":" ","subfields":[{"a":"chi"}]}},
          {"084":{"ind1":" ","ind2":" ","subfields":[{"a":"851.486"},{"2":"ncsclt"}]}},
          {"100":{"ind1":"1","ind2":" ","subfields":[{"a":"羅智成"},{"d":"1955-"}]}},
          {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"光之書"},{"b":"詩集"},{"c":"羅智成著"}]}},
          {"260":{"ind1":" ","ind2":" ","subfields":[{"b":"Old publisher"}]}},
          {"500":{"ind1":" ","ind2":" ","subfields":[{"a":"A note."}]}},
          {"653":{"ind1":" ","ind2":" ","subfields":[{"a":"現代詩"}]}},
          {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"},{"n":"0"}]}},
          {"999":{"ind1":" ","ind2":" ","subfields":[{"c":"42"},{"d":"42"}]}}
        ]}
        """;

    [Fact]
    public async Task Rule_3_changes_only_the_managed_places_and_sends_every_other_field_and_subfield_back_unchanged()
    {
        using var host = new KohaTestHost(api: Answer(Saved));

        await UpdateAsync(host, MigratedRecord, KohaTitles.Title(
            title: "光之書（新版）",
            materialTypeId: "MAG",
            isbn: "957-08-1246-x",
            publisherId: "12",
            languageIds: ["eng"]));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42"), request.Uri);
        Assert.Equal("application/marc-in-json", request.MediaType);
        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"001":"42"},
              {"005":"20261209161721.0"},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"957081246X"},{"c":"NT$300"}]}},
              {"041":{"ind1":"0","ind2":" ","subfields":[{"a":"eng"}]}},
              {"100":{"ind1":"1","ind2":" ","subfields":[{"d":"1955-"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"光之書（新版）"},{"b":"詩集"},{"c":"羅智成著"}]}},
              {"260":{"ind1":" ","ind2":" ","subfields":[{"b":"Old publisher"}]}},
              {"264":{"ind1":" ","ind2":"1","subfields":[{"b":"12"}]}},
              {"500":{"ind1":" ","ind2":" ","subfields":[{"a":"A note."}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"MAG"},{"n":"0"}]}},
              {"999":{"ind1":" ","ind2":" ","subfields":[{"c":"42"},{"d":"42"}]}}
            ]}
            """,
            request.Body);
    }

    [Fact]
    public async Task Rule_3_a_value_for_a_missing_field_adds_the_field_of_rule_7_in_the_order_of_the_tags()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string Bare = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"001":"42"},
              {"245":{"ind1":"0","ind2":"4","subfields":[{"a":"The old title"}]}},
              {"500":{"ind1":" ","ind2":" ","subfields":[{"a":"A note."}]}},
              {"999":{"ind1":" ","ind2":" ","subfields":[{"c":"42"},{"d":"42"}]}}
            ]}
            """;

        await UpdateAsync(host, Bare, KohaTitles.Title(
            title: "光之書",
            materialTypeId: "BK",
            isbn: "9789570812343",
            issn: "0376463x",
            classMark: "851.486",
            author: "羅智成",
            publisherId: "12",
            seriesId: "31",
            subject: "現代詩",
            languageIds: ["chi"],
            tagIds: ["41", "40"],
            binding: "hardcover"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"001":"42"},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"},{"q":"hardcover"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"0376-463X"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"a":"851.486"},{"2":"ncsclt"}]}},
              {"100":{"ind1":"1","ind2":" ","subfields":[{"a":"羅智成"}]}},
              {"245":{"ind1":"0","ind2":"4","subfields":[{"a":"光之書"}]}},
              {"264":{"ind1":" ","ind2":"1","subfields":[{"b":"12"}]}},
              {"490":{"ind1":"0","ind2":" ","subfields":[{"a":"31"}]}},
              {"500":{"ind1":" ","ind2":" ","subfields":[{"a":"A note."}]}},
              {"653":{"ind1":" ","ind2":" ","subfields":[{"a":"現代詩"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"41"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"40"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}},
              {"999":{"ind1":" ","ind2":" ","subfields":[{"c":"42"},{"d":"42"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Rule_3_changes_the_first_occurrence_and_adds_a_missing_subfield_to_the_first_field_with_the_tag()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string Repeated = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"111"}]}},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"222"},{"q":"paperback"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"2":"ddc"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """;

        await UpdateAsync(host, Repeated, KohaTitles.Title(
            title: "New",
            isbn: "9789570812343",
            classMark: "857",
            binding: "spiral"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"}]}},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"222"},{"q":"spiral"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"a":"857"},{"2":"ncsclt"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"New"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Rule_3_an_empty_value_removes_the_subfield_and_084_2_goes_with_084_a()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string WithExtras = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"q":"paperback"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"a":"851.486"},{"b":"8563"},{"2":"ncsclt"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """;

        await UpdateAsync(host, WithExtras, KohaTitles.Title(title: "Old", isbn: "9789570812343"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"b":"8563"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Brief_048_rule_3_a_value_replaces_the_first_022_a_and_keeps_the_other_subfields()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string WithIssn = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"022":{"ind1":"0","ind2":" ","subfields":[{"a":"1111-1111"},{"l":"2222-2222"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"3333-3333"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """;

        await UpdateAsync(host, WithIssn, KohaTitles.Title(title: "Old", issn: "0376 4583"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"022":{"ind1":"0","ind2":" ","subfields":[{"a":"0376-4583"},{"l":"2222-2222"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"3333-3333"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Theory]
    [InlineData("""[{"a":"0376-4583"}]""", "")]
    [InlineData("""[{"a":"0376-4583"},{"l":"2222-2222"}]""", """{"022":{"ind1":" ","ind2":" ","subfields":[{"l":"2222-2222"}]}},""")]
    public async Task Brief_048_rule_3_an_empty_issn_removes_022_a_and_the_field_when_no_subfield_is_left(string subfields, string kept)
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        var withIssn = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"q":"paperback"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":SUBFIELDS}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """.Replace("SUBFIELDS", subfields, StringComparison.Ordinal);

        await UpdateAsync(host, withIssn, KohaTitles.Title(title: "Old", binding: "paperback"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"q":"paperback"}]}},
              KEPT
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """.Replace("KEPT", kept, StringComparison.Ordinal),
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Brief_032_rule_4_replaces_the_a_of_the_first_041_and_every_690_in_order_and_keeps_the_rest()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string WithLists = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"041":{"ind1":"1","ind2":" ","subfields":[{"h":"fre"},{"a":"chi"},{"a":"jpn"},{"b":"eng"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"ger"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"490":{"ind1":"1","ind2":" ","subfields":[{"a":"30"},{"v":"3"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"39"}]}},
              {"700":{"ind1":"1","ind2":" ","subfields":[{"a":"Someone"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"40"},{"x":"kept nowhere"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """;

        await UpdateAsync(host, WithLists, KohaTitles.Title(
            title: "Old",
            isbn: "9789570812343",
            seriesId: "31",
            languageIds: ["eng", "chi"],
            tagIds: ["41", "40"]));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"}]}},
              {"041":{"ind1":"1","ind2":" ","subfields":[{"h":"fre"},{"a":"eng"},{"a":"chi"},{"b":"eng"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"ger"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"490":{"ind1":"1","ind2":" ","subfields":[{"a":"31"},{"v":"3"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"41"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"40"}]}},
              {"700":{"ind1":"1","ind2":" ","subfields":[{"a":"Someone"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Brief_032_no_tags_series_author_or_isbn_remove_their_subfields_and_the_fields_left_empty()
    {
        using var host = new KohaTestHost(api: Answer(Saved));
        const string WithLists = """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"},{"q":"paperback"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"100":{"ind1":"1","ind2":" ","subfields":[{"a":"羅智成"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"490":{"ind1":"0","ind2":" ","subfields":[{"a":"31"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"40"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"41"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """;

        await UpdateAsync(host, WithLists, KohaTitles.Title(title: "Old", binding: "paperback"));

        AssertRecord(
            """
            {"leader":"00301nam a22001457a 4500","fields":[
              {"020":{"ind1":" ","ind2":" ","subfields":[{"q":"paperback"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Old"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}}
            ]}
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Reads_the_record_as_marc_in_json_with_its_fields_and_its_whole_source()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaTitles.Marc(KohaTitles.CompleteRecord)));

        var result = await host.Resolve<IUpdateTitleGateway>()
            .ReadTitleRecordAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(("光之書", "BK", "paperback"), (result.Fields.Title, result.Fields.MaterialTypeId, result.Fields.Binding));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(KohaTitles.CompleteRecord), JsonNode.Parse(result.Source)));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42"), request.Uri);
        Assert.Equal("application/marc-in-json", Assert.Single(request.Headers.Accept).MediaType);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ReadAnswers => new()
    {
        { "404 without the code", () => KohaResponses.Status(HttpStatusCode.NotFound), "koha.invalid_response" },
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "200 not MARC-in-JSON", () => KohaTitles.Marc("""{"leader":"x"}"""), "koha.invalid_response" },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(ReadAnswers))]
    public async Task Rule_8_translates_each_answer_to_the_read_of_the_record(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IUpdateTitleGateway>()
            .ReadTitleRecordAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Rule_8_a_404_with_the_error_code_not_found_is_a_title_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(KohaTitles.BiblioNotFound));

        var result = await host.Resolve<IUpdateTitleGateway>()
            .ReadTitleRecordAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> WriteAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Bad record"}"""), "koha.invalid_response" },
        { "404", () => KohaTitles.BiblioNotFound(), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(WriteAnswers))]
    public async Task Rule_8_translates_each_answer_to_the_save_and_sends_it_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(host, KohaTitles.CompleteRecord, KohaTitles.Title()));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_the_deadline_expiring_on_the_save_is_unavailable_and_the_save_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Saved();
        });

        var pending = host.Resolve<IUpdateTitleGateway>().UpdateTitleAsync(
            KohaTitles.Id(42),
            new TitleRecord(new StoredTitle(), KohaTitles.CompleteRecord),
            KohaTitles.Title(),
            CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_a_connection_failure_on_the_save_is_unavailable_and_the_save_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(host, KohaTitles.CompleteRecord, KohaTitles.Title()));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_4_reads_every_item_with_its_item_type()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaTitles.Items(
            """{"item_id":17,"biblio_id":42,"item_type_id":"BK"}""",
            """{"item_id":18,"biblio_id":42,"item_type_id":null}""")));

        var result = await host.Resolve<IUpdateTitleGateway>()
            .ListCopyMaterialTypesAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.Equal([new CopyMaterialType(17, "BK"), new CopyMaterialType(18, null)], result);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items?_per_page=-1"), Assert.Single(host.Api.Requests).Uri);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ItemsAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "404", () => KohaTitles.BiblioNotFound(), "koha.invalid_response" },
        { "item_id 0", () => KohaTitles.Items("""{"item_id":0,"biblio_id":42}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(ItemsAnswers))]
    public async Task Rule_8_translates_each_failed_read_of_the_items(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IUpdateTitleGateway>()
            .ListCopyMaterialTypesAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Rule_4_sets_the_item_type_of_one_item_with_nothing_else_in_the_body()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(17, 42, "B1", null)));

        await SetAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"item_type_id":"MAG"}"""), body), body?.ToJsonString());
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> SetAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "404", () => KohaResponses.ItemNotFound(), "koha.invalid_response" },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"x"}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(SetAnswers))]
    public async Task Rule_8_translates_each_failed_change_of_an_item_and_sends_it_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_a_connection_failure_on_an_item_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_the_deadline_expiring_on_an_item_is_unavailable_and_the_change_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Item(17, 42, "B1", null);
        });

        var pending = host.Resolve<IUpdateTitleGateway>()
            .SetCopyMaterialTypeAsync(KohaTitles.Id(42), 17, "MAG", CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken))).Failure);
        Assert.Single(host.Api.Requests);
    }

    private static HttpResponseMessage Saved() => KohaResponses.Json(HttpStatusCode.OK, """{"id":42}""");

    private static void AssertRecord(string expected, string? body)
    {
        var sent = JsonNode.Parse(body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), sent), sent?.ToJsonString());
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task UpdateAsync(KohaTestHost host, string source, NewTitle title) =>
        host.Resolve<IUpdateTitleGateway>()
            .UpdateTitleAsync(KohaTitles.Id(42), new TitleRecord(new StoredTitle(), source), title, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task SetAsync(KohaTestHost host) =>
        host.Resolve<IUpdateTitleGateway>()
            .SetCopyMaterialTypeAsync(KohaTitles.Id(42), 17, "MAG", TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
