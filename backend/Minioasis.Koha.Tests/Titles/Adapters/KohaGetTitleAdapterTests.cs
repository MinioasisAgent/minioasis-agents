using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaGetTitleAdapterTests
{
    [Fact]
    public async Task Reads_the_record_as_marc_in_json_then_as_json_then_every_item_of_the_title_with_its_status()
    {
        using var host = new KohaTestHost(api: Answers(KohaTitles.Marc(KohaTitles.CompleteRecord), KohaTitles.BiblioJson(), KohaTitles.Items()));

        await GetAsync(host);

        Assert.Collection(
            host.Api.Requests,
            record =>
            {
                Assert.Equal(HttpMethod.Get, record.Method);
                Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42"), record.Uri);
                Assert.Equal("application/marc-in-json", Assert.Single(record.Headers.Accept).MediaType);
                Assert.Null(record.Body);
            },
            json =>
            {
                Assert.Equal(HttpMethod.Get, json.Method);
                Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42"), json.Uri);
                Assert.Equal("application/json", Assert.Single(json.Headers.Accept).MediaType);
                Assert.Null(json.Body);
            },
            items =>
            {
                Assert.Equal(HttpMethod.Get, items.Method);
                Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items?_per_page=-1"), items.Uri);
                Assert.Equal("application/json", Assert.Single(items.Headers.Accept).MediaType);
                Assert.Equal(["_status,checkout.patron"], items.Headers.GetValues("x-koha-embed"));
                Assert.Null(items.Body);
            });
    }

    [Fact]
    public async Task Rule_013_8_reads_each_field_from_the_place_where_rule_7_writes_it()
    {
        using var host = new KohaTestHost(api: Answers(KohaTitles.Marc(KohaTitles.CompleteRecord), KohaTitles.BiblioJson(), KohaTitles.Items()));

        var result = await GetAsync(host);

        Assert.NotNull(result);
        AssertTitle(
            new StoredTitle
            {
                Title = "光之書",
                MaterialTypeId = "BK",
                Isbn = "9789570812345",
                ClassMark = "851.486",
                Author = "羅智成",
                Publisher = "聯經",
                Subject = "現代詩",
                LanguageIds = ["chi"],
                Binding = "softcover",
            },
            result!.Title);
    }

    [Fact]
    public async Task Brief_032_reads_the_series_the_languages_of_the_first_041_and_the_first_a_of_each_690_in_order()
    {
        const string fields = """
            [
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"},{"h":"eng"},{"a":""},{"a":"jpn"}]}},
              {"041":{"ind1":"1","ind2":" ","subfields":[{"a":"fre"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"T"}]}},
              {"264":{"ind1":" ","ind2":"1","subfields":[{"b":"12"}]}},
              {"490":{"ind1":"0","ind2":" ","subfields":[{"a":"31"},{"v":"3"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"41"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"x":"no a"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":"Poetry"},{"a":"second a"}]}},
              {"690":{"ind1":" ","ind2":" ","subfields":[{"a":""},{"a":"40"}]}}
            ]
            """;
        using var host = new KohaTestHost(api: Answers(KohaTitles.Record(fields), KohaTitles.BiblioJson(), KohaTitles.Items()));

        var result = await GetAsync(host);

        AssertTitle(
            new StoredTitle
            {
                Title = "T",
                Publisher = "12",
                Series = "31",
                LanguageIds = ["chi", "jpn"],
                Tags = ["41", "Poetry", "40"],
            },
            result!.Title);
    }

    [Theory]
    [InlineData("""{"490":{"ind1":"0","ind2":" ","subfields":[{"a":5}]}}""")]
    [InlineData("""{"690":{"ind1":" ","ind2":" ","subfields":"40"}}""")]
    [InlineData("""{"041":{"ind1":" ","ind2":" ","subfields":[["chi"]]}}""")]
    public async Task Brief_032_a_series_tag_or_language_field_that_is_not_marc_in_json_is_an_invalid_response(string field)
    {
        using var host = new KohaTestHost(api: Answers(KohaTitles.Record($"[{field}]"), KohaTitles.BiblioJson(), KohaTitles.Items()));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(host));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task Rule_013_8_and_048_4_take_the_first_occurrence_as_the_record_holds_it_and_read_no_other_place()
    {
        const string fields = """
            [
              {"001":"42"},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"z":"9780000000000"},{"q":"hardcover"}]}},
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812345"},{"q":"softcover"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"l":"1111-1111"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"0376458x"},{"a":"2222-2222"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"3333-3333"}]}},
              {"100":{"ind1":"0","ind2":" ","subfields":[{"a":"First author"},{"a":"Second name"}]}},
              {"100":{"ind1":"1","ind2":" ","subfields":[{"a":"Second author"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"b":"Subtitle only"}]}},
              {"260":{"ind1":" ","ind2":" ","subfields":[{"b":"Publisher in 260"}]}},
              {"650":{"ind1":" ","ind2":"0","subfields":[{"a":"Subject in 650"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"a":""}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"BK"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"MAG"}]}}
            ]
            """;
        using var host = new KohaTestHost(api: Answers(KohaTitles.Record(fields), KohaTitles.BiblioJson(), KohaTitles.Items()));

        var result = await GetAsync(host);

        AssertTitle(
            new StoredTitle { Isbn = "9789570812345", Issn = "0376458x", Binding = "hardcover", Author = "First author", MaterialTypeId = "BK" },
            result!.Title);
    }

    [Fact]
    public async Task Returns_each_item_with_its_number_barcode_call_number_and_source_in_kohas_order()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, "B3", null, "誠品書店"),
                KohaTitles.CopyJson(17, null, "851.486 8563:2"),
                KohaTitles.CopyJson(18, null, null, ""))));

        var result = await GetAsync(host);

        Assert.Equal(
            [new StoredCopy(30, "B3", null, "誠品書店", null), new StoredCopy(17, null, "851.486 8563:2", null, null), new StoredCopy(18, null, null, null, null)],
            result!.Copies.Select(copy => copy.Copy));
    }

    [Fact]
    public async Task Rule_027_1_each_copy_has_kohas_status_codes_unchanged_and_in_kohas_order()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, status: """["on_hold","checked_out","a_future_code"]"""),
                KohaTitles.CopyJson(17, status: """["available"]"""),
                KohaTitles.CopyJson(18, status: "[]"))));

        var result = await GetAsync(host);

        Assert.Equal(
            [["on_hold", "checked_out", "a_future_code"], ["available"], []],
            result!.Copies.Select(copy => copy.Status));
    }

    [Fact]
    public async Task Rule_027_2_each_copy_has_kohas_checkouts_count_or_0_and_its_last_checkout_date()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, checkouts: "7", lastCheckout: "\"2026-12-11\""),
                KohaTitles.CopyJson(17, checkouts: "null", lastCheckout: "null"),
                KohaTitles.CopyJson(18, checkouts: "0"),
                """{"item_id":19,"_status":["available"]}""")));

        var result = await GetAsync(host);

        Assert.Equal(
            [new CheckoutSummary(7, new DateOnly(2026, 12, 11)), new CheckoutSummary(0, null), new CheckoutSummary(0, null), new CheckoutSummary(0, null)],
            result!.Copies.Select(copy => copy.Checkouts));
    }

    [Fact]
    public async Task Rule_031_1_each_copy_has_kohas_replacement_price_and_none_for_null_0_or_a_missing_price()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, price: "45.9"),
                KohaTitles.CopyJson(17, price: "999999.99"),
                KohaTitles.CopyJson(18, price: "null"),
                KohaTitles.CopyJson(19, price: "0"),
                """{"item_id":20,"_status":["available"]}""")));

        var result = await GetAsync(host);

        Assert.Equal([45.9m, 999999.99m, null, null, null], result!.Copies.Select(copy => copy.Copy.Price));
    }

    [Fact]
    public async Task Brief_031_and_brief_037_each_copy_on_loan_has_its_loans_number_the_borrowers_number_and_the_due_date_time_with_kohas_offset()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, status: """["checked_out"]""", checkout: KohaTitles.CheckoutJson(7, "2026-12-27T23:59:00+08:00")),
                KohaTitles.CopyJson(17, checkout: "null"),
                """{"item_id":18,"_status":["available"]}""")));

        var result = await GetAsync(host);

        var loans = result!.Copies.Select(copy => copy.Loan).ToList();
        Assert.Equal((1, 7), (loans[0]!.LoanId.Value, loans[0]!.PatronId.Value));
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 23, 59, 0, TimeSpan.FromHours(8)), loans[0]!.DueAt);
        Assert.Equal(TimeSpan.FromHours(8), loans[0]!.DueAt.Offset);
        Assert.Equal([null, null], loans.Skip(1));
    }

    [Fact]
    public async Task Rule_027_5_each_copy_on_loan_has_the_patron_that_koha_embeds_in_its_checkout_or_none()
    {
        const string due = "2026-12-27T23:59:00+08:00";
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.Items(
                KohaTitles.CopyJson(
                    30,
                    status: """["checked_out"]""",
                    checkout: KohaTitles.CheckoutJson(7, due, """{"patron_id":7,"cardnumber":"123","firstname":"Ali","surname":"bin Ahmad","email":"ali@example.org"}""")),
                KohaTitles.CopyJson(31, status: """["checked_out"]""", checkout: KohaTitles.CheckoutJson(8, due, """{"patron_id":8,"cardnumber":null,"firstname":"","surname":"Tan"}""")),
                KohaTitles.CopyJson(32, status: """["checked_out"]""", checkout: KohaTitles.CheckoutJson(9, due, "null")),
                KohaTitles.CopyJson(33, status: """["checked_out"]""", checkout: KohaTitles.CheckoutJson(10, due)),
                KohaTitles.CopyJson(34, checkout: "null"))));

        var result = await GetAsync(host);

        var borrowers = result!.Copies.Select(copy => copy.Loan?.Borrower).ToList();
        Assert.Equal((7, "123", "Ali", "bin Ahmad"), (borrowers[0]!.Id.Value, borrowers[0]!.CardNumber, borrowers[0]!.FirstName, borrowers[0]!.LastName));
        Assert.Equal((8, null, null, "Tan"), (borrowers[1]!.Id.Value, borrowers[1]!.CardNumber, borrowers[1]!.FirstName, borrowers[1]!.LastName));
        Assert.Equal([null, null, null], borrowers.Skip(2));
        Assert.Equal([9, 10], result.Copies.Skip(2).Take(2).Select(copy => copy.Loan!.PatronId.Value));
    }

    [Fact]
    public async Task Rule_027_4_the_last_modified_time_is_kohas_timestamp_with_its_offset_unchanged()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson("\"2026-12-11T10:59:04+08:00\""),
            KohaTitles.Items()));

        var result = await GetAsync(host);

        Assert.Equal(new DateTimeOffset(2026, 12, 11, 10, 59, 4, TimeSpan.FromHours(8)), result!.LastModified);
        Assert.Equal(TimeSpan.FromHours(8), result!.LastModified!.Value.Offset);
    }

    [Theory]
    [InlineData("null")]
    [InlineData(null)]
    public async Task Rule_027_4_a_title_without_a_timestamp_has_no_last_modified_time(string? timestamp)
    {
        var json = timestamp is null
            ? KohaResponses.Json(HttpStatusCode.OK, """{"biblio_id":42}""")
            : KohaTitles.BiblioJson(timestamp);
        using var host = new KohaTestHost(api: Answers(KohaTitles.Marc(KohaTitles.CompleteRecord), json, KohaTitles.Items()));

        var result = await GetAsync(host);

        Assert.NotNull(result);
        Assert.Null(result!.LastModified);
    }

    [Fact]
    public async Task A_title_that_koha_does_not_have_is_not_found_and_its_items_are_not_requested()
    {
        using var host = new KohaTestHost(api: Answers(KohaTitles.BiblioNotFound()));

        var result = await GetAsync(host);

        Assert.Null(result);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task A_title_removed_between_the_reads_is_not_found()
    {
        using var beforeJson = new KohaTestHost(api: Answers(KohaTitles.Marc(KohaTitles.CompleteRecord), KohaTitles.BiblioNotFound()));
        using var beforeItems = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(),
            KohaTitles.BiblioNotFound()));

        Assert.Null(await GetAsync(beforeJson));
        Assert.Null(await GetAsync(beforeItems));
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> RecordAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html></html>", "text/html"), "koha.invalid_response" },
        { "404 with another code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x","error_code":"other"}"""), "koha.invalid_response" },
        { "406", () => KohaResponses.Json(HttpStatusCode.NotAcceptable, """["application/json"]"""), "koha.invalid_response" },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<record/>", "application/marcxml+xml"), "koha.invalid_response" },
        { "200 array", () => KohaTitles.Marc("[]"), "koha.invalid_response" },
        { "200 without fields", () => KohaTitles.Marc("""{"leader":"x"}"""), "koha.invalid_response" },
        { "fields not an array", () => KohaTitles.Record("{}"), "koha.invalid_response" },
        { "field not an object", () => KohaTitles.Record("""["245"]"""), "koha.invalid_response" },
        { "245 without subfields", () => KohaTitles.Record("""[{"245":{"ind1":"1","ind2":"0"}}]"""), "koha.invalid_response" },
        { "245 as text", () => KohaTitles.Record("""[{"245":"title"}]"""), "koha.invalid_response" },
        { "subfield not an object", () => KohaTitles.Record("""[{"245":{"subfields":["a"]}}]"""), "koha.invalid_response" },
        { "subfield value a number", () => KohaTitles.Record("""[{"245":{"subfields":[{"a":5}]}}]"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(RecordAnswers))]
    public async Task Rule_013_10_translates_each_answer_to_the_record_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(answer()));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Ignores_a_field_that_rule_7_does_not_write_whatever_its_shape()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Record("""[{"005":"20261209161721.0"},{"999":5},{"245":{"subfields":[{"a":"T"}]}}]"""),
            KohaTitles.BiblioJson(),
            KohaTitles.Items()));

        var result = await GetAsync(host);

        AssertTitle(new StoredTitle { Title = "T" }, result!.Title);
    }

    [Fact]
    public async Task Decision_034_4_the_title_was_added_on_kohas_creation_date_and_each_copy_on_its_acquisition_date()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(creationDate: "\"2026-12-01\""),
            KohaTitles.Items(
                KohaTitles.CopyJson(30, acquisitionDate: "\"2026-12-02\"", timestamp: "\"2026-12-11T16:20:05+08:00\""),
                KohaTitles.CopyJson(17, acquisitionDate: "null", timestamp: "null"),
                """{"item_id":18,"_status":["available"]}""")));

        var result = await GetAsync(host);

        Assert.Equal(new DateOnly(2026, 12, 1), result!.DateAdded);
        Assert.Equal([new DateOnly(2026, 12, 2), null, null], result!.Copies.Select(copy => copy.DateAdded));
        Assert.Equal(
            [new DateTimeOffset(2026, 12, 11, 16, 20, 5, TimeSpan.FromHours(8)), null, null],
            result!.Copies.Select(copy => copy.LastModified));
        Assert.Equal(TimeSpan.FromHours(8), result!.Copies[0].LastModified!.Value.Offset);
    }

    [Fact]
    public async Task Decision_034_4_a_title_without_a_creation_date_has_no_date_added()
    {
        using var host = new KohaTestHost(api: Answers(
            KohaTitles.Marc(KohaTitles.CompleteRecord),
            KohaTitles.BiblioJson(creationDate: "null"),
            KohaTitles.Items()));

        var result = await GetAsync(host);

        Assert.NotNull(result);
        Assert.Null(result!.DateAdded);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> JsonRecordAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x"}"""), "koha.invalid_response" },
        { "406", () => KohaResponses.Json(HttpStatusCode.NotAcceptable, """["application/marc-in-json"]"""), "koha.invalid_response" },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<record/>", "application/marcxml+xml"), "koha.invalid_response" },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), "koha.invalid_response" },
        { "timestamp without offset", () => KohaTitles.BiblioJson("\"2026-12-11T10:59:04\""), "koha.invalid_response" },
        { "timestamp a date", () => KohaTitles.BiblioJson("\"2026-12-11\""), "koha.invalid_response" },
        { "timestamp a number", () => KohaTitles.BiblioJson("1765421944"), "koha.invalid_response" },
        { "creation_date a date-time", () => KohaTitles.BiblioJson(creationDate: "\"2026-12-11T10:59:04+08:00\""), "koha.invalid_response" },
        { "creation_date a number", () => KohaTitles.BiblioJson(creationDate: "20261211"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(JsonRecordAnswers))]
    public async Task Translates_each_answer_to_the_record_as_json_as_the_other_reads_do(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        var requests = 0;
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(
            Interlocked.Increment(ref requests) == 1 ? KohaTitles.Marc(KohaTitles.CompleteRecord) : answer()));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.DoesNotContain(host.Api.Requests, request => request.Uri.AbsolutePath.EndsWith("/items", StringComparison.Ordinal));
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ItemAnswers => new()
    {
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable" },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x"}"""), "koha.invalid_response" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "item_id 0", () => KohaTitles.Items(KohaTitles.CopyJson(0, "B1")), "koha.invalid_response" },
        { "item_id text", () => KohaTitles.Items("""{"item_id":"5","_status":["available"]}"""), "koha.invalid_response" },
        { "barcode a number", () => KohaTitles.Items("""{"item_id":5,"external_id":5,"_status":["available"]}"""), "koha.invalid_response" },
        { "without _status", () => KohaTitles.Items("""{"item_id":5}"""), "koha.invalid_response" },
        { "_status null", () => KohaTitles.Items(KohaTitles.CopyJson(5, status: "null")), "koha.invalid_response" },
        { "_status text", () => KohaTitles.Items(KohaTitles.CopyJson(5, status: "\"available\"")), "koha.invalid_response" },
        { "_status with a number", () => KohaTitles.Items(KohaTitles.CopyJson(5, status: """["available",1]""")), "koha.invalid_response" },
        { "checkouts_count negative", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkouts: "-1")), "koha.invalid_response" },
        { "checkouts_count text", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkouts: "\"3\"")), "koha.invalid_response" },
        { "checkouts_count a fraction", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkouts: "1.5")), "koha.invalid_response" },
        { "last_checkout_date a date-time", () => KohaTitles.Items(KohaTitles.CopyJson(5, lastCheckout: "\"2026-12-11T08:00:00+08:00\"")), "koha.invalid_response" },
        { "last_checkout_date a number", () => KohaTitles.Items(KohaTitles.CopyJson(5, lastCheckout: "20261211")), "koha.invalid_response" },
        { "replacement_price text", () => KohaTitles.Items(KohaTitles.CopyJson(5, price: "\"45.90\"")), "koha.invalid_response" },
        { "checkout text", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkout: "\"x\"")), "koha.invalid_response" },
        { "checkout without patron_id", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkout: """{"checkout_id":1,"due_date":"2026-12-27T23:59:00+08:00"}""")), "koha.invalid_response" },
        { "checkout without due_date", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkout: """{"checkout_id":1,"patron_id":7}""")), "koha.invalid_response" },
        { "checkout without checkout_id", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkout: """{"patron_id":7,"due_date":"2026-12-27T23:59:00+08:00"}""")), "koha.invalid_response" },
        { "acquisition_date a date-time", () => KohaTitles.Items(KohaTitles.CopyJson(5, acquisitionDate: "\"2026-12-11T08:00:00+08:00\"")), "koha.invalid_response" },
        { "timestamp without offset", () => KohaTitles.Items(KohaTitles.CopyJson(5, timestamp: "\"2026-12-11 08:00:00\"")), "koha.invalid_response" },
        { "checkout due_date without offset", () => KohaTitles.Items(KohaTitles.CopyJson(5, checkout: KohaTitles.CheckoutJson(7, "2026-12-27T23:59:00"))), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(ItemAnswers))]
    public async Task Rule_013_10_translates_each_answer_to_the_items_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        var requests = 0;
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(Interlocked.Increment(ref requests) switch
        {
            1 => KohaTitles.Marc(KohaTitles.CompleteRecord),
            2 => KohaTitles.BiblioJson(),
            _ => answer(),
        }));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => GetAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    /// <summary>Answers each request with the next answer, in order.</summary>
    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answers(params HttpResponseMessage[] answers)
    {
        var next = 0;
        return (_, _) => Task.FromResult(answers[Interlocked.Increment(ref next) - 1]);
    }

    /// <summary>Compares every field, the lists by their entries in order.</summary>
    private static void AssertTitle(StoredTitle expected, StoredTitle? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.LanguageIds, actual.LanguageIds);
        Assert.Equal(expected.Tags, actual.Tags);
        string[] none = [];
        Assert.Equal(expected with
        {
            LanguageIds = none,
            Tags = none
        }, actual with
        {
            LanguageIds = none,
            Tags = none
        });
    }

    private static Task<TitleWithCopies?> GetAsync(KohaTestHost host) =>
        host.Resolve<IGetTitleGateway>()
            .GetTitleAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
