using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.Titles.TestDoubles;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Titles.Endpoints;

/// <summary>
/// The five routes of brief 013 that brief 010 keeps, through the real endpoints, mapper, and use cases, with only the gateways replaced
/// (TS-005).
/// </summary>
public sealed class TitleEndpointsTests
{
    private const string CompleteTitle = """
        { "title": " 光之書 ", "materialTypeId": "BK", "isbn": "978-957-08-1234-5", "classMark": "851.486",
          "author": "羅智成", "publisher": "聯經", "subject": "現代詩", "languageId": "chi", "binding": "paperback",
          "other": 1 }
        """;

    [Fact]
    public async Task Lists_the_material_types_ordered_by_name()
    {
        await using var factory = HostWith(new FakeTitleGateways());

        using var response = await GetAsync(factory, "/api/v1/material-types");

        await AssertJsonAsync(response, HttpStatusCode.OK, """[ { "id": "BK", "name": "Book" }, { "id": "MAG", "name": "Magazine" } ]""");
    }

    [Fact]
    public async Task Lists_the_languages_ordered_by_name()
    {
        await using var factory = HostWith(new FakeTitleGateways());

        using var response = await GetAsync(factory, "/api/v1/languages");

        await AssertJsonAsync(response, HttpStatusCode.OK, """[ { "id": "chi", "name": "Chinese" }, { "id": "eng", "name": "English" } ]""");
    }

    [Fact]
    public async Task Adds_a_title_answers_201_with_its_id_and_the_checked_fields_reach_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles", CompleteTitle);

        await AssertJsonAsync(response, HttpStatusCode.Created, """{ "id": "42" }""");
        Assert.Equal(["listMaterialTypes", "listLanguages", "find Publishers 聯經", "addTitle"], koha.Calls);
        var sent = koha.SentTitle!;
        Assert.Equal(
            ("光之書", "BK", "9789570812345", "851.486", "羅智成", "聯經", "現代詩", "chi", "paperback"),
            (sent.Title, sent.MaterialTypeId, sent.Isbn, sent.ClassMark, sent.Author, sent.Publisher, sent.Subject, sent.LanguageId, sent.Binding));
    }

    public static TheoryData<string, string?, string?> MalformedTitles => new()
    {
        { "no body", null, null },
        { "array", """["光之書"]""", "application/json" },
        { "not JSON", "title=x", "application/json" },
        { "text/plain", """{"title":"x","materialTypeId":"BK"}""", "text/plain" },
        { "title a number", """{"title":5,"materialTypeId":"BK"}""", "application/json" },
        { "binding a number", """{"title":"x","materialTypeId":"BK","binding":1}""", "application/json" },
        { "language an object", """{"title":"x","materialTypeId":"BK","languageId":{}}""", "application/json" },
        { "isbn an unpaired surrogate", """{"title":"x","materialTypeId":"BK","isbn":"\ud800"}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedTitles))]
    public async Task A_body_that_is_not_a_json_object_of_strings_is_refused_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/titles", body, contentType);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.True(koha.Calls.Count == 0, name);
    }

    public static TheoryData<string, string, string, string> InvalidTitles => new()
    {
        { """{"title":" ","materialTypeId":"BK"}""", "titles.invalid_title", "Invalid title", "The title must have from 1 to 255 characters." },
        { """{"title":"x"}""", "titles.invalid_material_type", "Invalid material type", "Choose a material type from the list." },
        { """{"title":"x","materialTypeId":"BK","isbn":"12345"}""", "titles.invalid_isbn", "Invalid ISBN", "The ISBN must have 13 digits, or 10 characters of which the last may be X." },
        { """{"title":"x","materialTypeId":"BK","classMark":"85"}""", "titles.invalid_class_mark", "Invalid class mark", "The class mark must be three digits, optionally followed by a point and up to 8 digits." },
        { $$"""{"title":"x","materialTypeId":"BK","author":"{{new string('a', 256)}}"}""", "titles.invalid_author", "Invalid author", "The author must have at most 255 characters." },
        { $$"""{"title":"x","materialTypeId":"BK","publisher":"{{new string('a', 256)}}"}""", "titles.invalid_publisher", "Invalid publisher", "Choose a publisher from the list." },
        { $$"""{"title":"x","materialTypeId":"BK","subject":"{{new string('a', 256)}}"}""", "titles.invalid_subject", "Invalid subject", "The subject must have at most 255 characters." },
        { """{"title":"x","materialTypeId":"BK","binding":"leather"}""", "titles.invalid_binding", "Invalid binding", "Choose a binding from the list." },
    };

    [Theory]
    [MemberData(nameof(InvalidTitles))]
    public async Task Rules_013_2_to_5_an_invalid_field_answers_400_with_its_text_without_calling_koha(string body, string code, string title, string detail)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("""{"title":"x","materialTypeId":"NOPE"}""", "titles.invalid_material_type", "Invalid material type", "Choose a material type from the list.")]
    [InlineData("""{"title":"x","materialTypeId":"BK","languageId":"xx"}""", "titles.invalid_language", "Invalid language", "Choose a language from the list.")]
    public async Task Rule_013_5_a_code_that_koha_does_not_hold_answers_400_without_a_write(string body, string code, string title, string detail)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.DoesNotContain("addTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_026_5_a_publisher_that_is_not_in_the_list_answers_400_with_its_text_and_no_title_is_added()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles", """{"title":"x","materialTypeId":"BK","publisher":"Unknown Press"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_publisher", "Invalid publisher", "Choose a publisher from the list.");
        Assert.Equal(["listMaterialTypes", "listLanguages", "find Publishers Unknown Press"], koha.Calls);
    }

    [Fact]
    public async Task Rule_026_5_a_source_that_is_not_in_the_list_answers_400_with_its_text_and_no_copy_is_added()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles/42/copies", """{"barcode":"B1","source":"Nowhere"}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_source", "Invalid source", "Choose a source from the list.");
        Assert.Equal(["find Sources Nowhere"], koha.Calls);
    }

    [Fact]
    public async Task Gets_a_title_with_every_property_of_the_contract_and_the_route_value_reaches_koha()
    {
        var koha = new FakeTitleGateways
        {
            GetTitleResult = GetTitleGatewayResult.Found(
                new StoredTitle { Title = "光之書", MaterialTypeId = "BK", Isbn = "9789570812345", LanguageId = "chi", Binding = "paperback" },
                new DateTimeOffset(2026, 12, 10, 14, 5, 31, TimeSpan.FromHours(8)),
                [
                    new(new StoredCopy(30, "B2", null, null, null), ["available"], new CheckoutSummary(0, null), null),
                    new(new StoredCopy(17, "B000123", "851.486 8563:2", "誠品書店", 45.9m), ["checked_out", "on_hold"], new CheckoutSummary(7, new DateOnly(2026, 12, 11)), null),
                ]),
        };
        await using var factory = HostWith(koha);

        using var response = await GetAsync(factory, "/api/v1/titles/42");

        await AssertJsonAsync(
            response,
            HttpStatusCode.OK,
            """
            { "id": "42", "title": "光之書", "materialType": { "id": "BK", "name": "Book" }, "isbn": "9789570812345",
              "classMark": null, "author": null, "publisher": null, "subject": null,
              "language": { "id": "chi", "name": "Chinese" }, "binding": "paperback",
              "lastModified": "2026-12-10T14:05:31+08:00", "checkoutCount": 7, "lastCheckout": "2026-12-11",
              "copies": [ { "id": "17", "barcode": "B000123", "shelfMark": "851.486 8563:2", "source": "誠品書店", "price": 45.9,
                            "status": [ "checked_out", "on_hold" ], "checkoutCount": 7, "lastCheckout": "2026-12-11" },
                          { "id": "30", "barcode": "B2", "shelfMark": null, "source": null, "price": null,
                            "status": [ "available" ], "checkoutCount": 0, "lastCheckout": null } ] }
            """);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
    }

    [Fact]
    public async Task A_title_without_material_type_and_language_has_null_for_both()
    {
        await using var factory = HostWith(new FakeTitleGateways());

        using var response = await GetAsync(factory, "/api/v1/titles/42");

        await AssertJsonAsync(
            response,
            HttpStatusCode.OK,
            """
            { "id": "42", "title": null, "materialType": null, "isbn": null, "classMark": null, "author": null,
              "publisher": null, "subject": null, "language": null, "binding": null,
              "lastModified": null, "checkoutCount": 0, "lastCheckout": null, "copies": [] }
            """);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("%20")]
    public async Task Rule_013_1_an_invalid_title_number_answers_400_on_both_routes_without_calling_koha(string id)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var read = await GetAsync(factory, $"/api/v1/titles/{id}");
        using var copy = await PostAsync(factory, $"/api/v1/titles/{id}/copies", "not JSON");

        const string detail = "The title identifier must be a valid positive identifier.";
        await ProblemAssert.HasShapeAsync(read, HttpStatusCode.BadRequest, "titles.invalid_identifier", "Invalid title identifier", detail);
        await ProblemAssert.HasShapeAsync(copy, HttpStatusCode.BadRequest, "titles.invalid_identifier", "Invalid title identifier", detail);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_title_that_koha_does_not_have_answers_404_on_both_routes()
    {
        var koha = new FakeTitleGateways
        {
            GetTitleResult = GetTitleGatewayResult.Failed(GetTitleOutcome.NotFound),
            AddCopyResult = AddCopyGatewayResult.Failed(AddCopyOutcome.TitleNotFound),
        };
        await using var factory = HostWith(koha);

        using var read = await GetAsync(factory, "/api/v1/titles/42");
        using var copy = await PostAsync(factory, "/api/v1/titles/42/copies", """{"barcode":"B1"}""");

        const string detail = "No title was found with identifier 42.";
        await ProblemAssert.HasShapeAsync(read, HttpStatusCode.NotFound, "titles.not_found", "Title not found", detail);
        await ProblemAssert.HasShapeAsync(copy, HttpStatusCode.NotFound, "titles.not_found", "Title not found", detail);
    }

    /// <remarks>The answer holds exactly five properties: it leaves out status, checkoutCount, and lastCheckout (brief 027).</remarks>
    [Fact]
    public async Task Adds_a_copy_answers_201_with_the_copy_and_the_route_value_and_body_reach_koha()
    {
        var koha = new FakeTitleGateways
        {
            AddCopyResult = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", "851.486 8563:2", "Book Fair", 45.9m)),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(
            factory,
            "/api/v1/titles/42/copies",
            """{"barcode":" B000123 ","shelfMark":" 851.486 8563:2 ","source":" book fair ","price":45.90,"other":1}""");

        await AssertJsonAsync(
            response,
            HttpStatusCode.Created,
            """{ "id": "17", "barcode": "B000123", "shelfMark": "851.486 8563:2", "source": "Book Fair", "price": 45.9 }""");
        Assert.Equal(["find Sources book fair", "addCopy"], koha.Calls);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Equal(
            ("B000123", "851.486 8563:2", "Book Fair", (decimal?)45.90m),
            (koha.SentCopy!.Barcode, koha.SentCopy.ShelfMark, koha.SentCopy.Source, koha.SentCopy.Price));
    }

    [Fact]
    public async Task Rule_031_1_adds_a_copy_with_a_null_price_and_sends_no_price_to_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, "/api/v1/titles/42/copies", """{"barcode":"B000123","price":null}""");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["addCopy"], koha.Calls);
        Assert.Null(koha.SentCopy!.Price);
    }

    public static TheoryData<string?, string?, string, string, string> InvalidCopies => new()
    {
        { null, null, "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"barcode":"B1"}""", "text/plain", "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"barcode":12}""", "application/json", "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"barcode":"B1","shelfMark":5}""", "application/json", "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"shelfMark":"S"}""", "application/json", "titles.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters." },
        { """{"barcode":"123456789012345678901234567890123"}""", "application/json", "titles.invalid_barcode", "Invalid barcode", "The barcode must have from 1 to 32 characters." },
        { $$"""{"barcode":"B1","shelfMark":"{{new string('s', 256)}}"}""", "application/json", "titles.invalid_shelf_mark", "Invalid shelf mark", "The shelf mark must have at most 255 characters." },
        { """{"barcode":"B1","source":7}""", "application/json", "titles.invalid_request", "Invalid request", "The request must be a JSON object." },
    };

    [Theory]
    [MemberData(nameof(InvalidCopies))]
    public async Task Rule_013_6_an_invalid_copy_answers_400_without_calling_koha(string? body, string? contentType, string code, string title, string detail)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/titles/42/copies", body, contentType);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_013_10_a_barcode_in_use_answers_409_with_the_barcode()
    {
        await using var factory = HostWith(new FakeTitleGateways { AddCopyResult = AddCopyGatewayResult.Failed(AddCopyOutcome.BarcodeInUse) });

        using var response = await PostAsync(factory, "/api/v1/titles/42/copies", """{"barcode":" B000123 "}""");

        await ProblemAssert.HasShapeAsync(
            response, HttpStatusCode.Conflict, "titles.barcode_in_use", "Barcode already in use", "Another copy already has the barcode B000123.");
    }

    public static TheoryData<string, HttpStatusCode> KohaFailures()
    {
        var data = new TheoryData<string, HttpStatusCode>();
        foreach (var route in new[] { "material types", "languages", "add title", "get title", "add copy" })
        {
            data.Add(route, HttpStatusCode.InternalServerError);
            data.Add(route, HttpStatusCode.BadGateway);
            data.Add(route, HttpStatusCode.ServiceUnavailable);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(KohaFailures))]
    public async Task Rule_013_10_masks_each_koha_failure_of_each_route_and_logs_the_operation(string route, HttpStatusCode status)
    {
        var (list, addTitle, getTitle, addCopy) = status switch
        {
            HttpStatusCode.InternalServerError => (ListOutcome.AuthenticationFailed, AddTitleOutcome.AuthenticationFailed, GetTitleOutcome.AuthenticationFailed, AddCopyOutcome.AuthenticationFailed),
            HttpStatusCode.BadGateway => (ListOutcome.InvalidResponse, AddTitleOutcome.InvalidResponse, GetTitleOutcome.InvalidResponse, AddCopyOutcome.InvalidResponse),
            _ => (ListOutcome.Unavailable, AddTitleOutcome.Unavailable, GetTitleOutcome.Unavailable, AddCopyOutcome.Unavailable),
        };
        var koha = new FakeTitleGateways();
        var (method, path, body, operation) = route switch
        {
            "material types" => (HttpMethod.Get, "/api/v1/material-types", null, "titles.list_material_types"),
            "languages" => (HttpMethod.Get, "/api/v1/languages", null, "titles.list_languages"),
            "add title" => (HttpMethod.Post, "/api/v1/titles", """{"title":"x","materialTypeId":"BK"}""", "titles.add"),
            "get title" => (HttpMethod.Get, "/api/v1/titles/42", null, "titles.get"),
            _ => (HttpMethod.Post, "/api/v1/titles/42/copies", """{"barcode":"B1"}""", "titles.add_copy"),
        };
        koha.MaterialTypes = route == "material types" ? ListGatewayResult<CatalogueValue>.Failed(list) : koha.MaterialTypes;
        koha.Languages = route == "languages" ? ListGatewayResult<CatalogueValue>.Failed(list) : koha.Languages;
        koha.AddTitleResult = AddTitleGatewayResult.Failed(addTitle);
        koha.GetTitleResult = GetTitleGatewayResult.Failed(getTitle);
        koha.AddCopyResult = AddCopyGatewayResult.Failed(addCopy);
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, method, path, body, body is null ? null : "application/json");

        await ProblemAssert.IsMaskedAsync(response, status);
        Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains(operation, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refuses_every_route_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);
        var client = factory.CreateClient();
        var cancellation = TestContext.Current.CancellationToken;

        using var materialTypes = await client.GetAsync("/api/v1/material-types", cancellation);
        using var languages = await client.GetAsync("/api/v1/languages", cancellation);
        using var title = await client.GetAsync("/api/v1/titles/42", cancellation);
        using var added = await client.PostAsync("/api/v1/titles", Json("""{"title":"x","materialTypeId":"BK"}"""), cancellation);
        using var copy = await client.PostAsync("/api/v1/titles/42/copies", Json("""{"barcode":"B1"}"""), cancellation);

        Assert.All([materialTypes, languages, title, added, copy], response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.Empty(koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeTitleGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListMaterialTypesGateway>();
            services.RemoveAll<IListLanguagesGateway>();
            services.RemoveAll<IAddTitleGateway>();
            services.RemoveAll<ISearchTitlesGateway>();
            services.RemoveAll<IGetTitleGateway>();
            services.RemoveAll<IAddCopyGateway>();
            services.RemoveAll<IFindCatalogueEntryGateway>();
            services.AddSingleton<IListMaterialTypesGateway>(koha);
            services.AddSingleton<IListLanguagesGateway>(koha);
            services.AddSingleton<IAddTitleGateway>(koha);
            services.AddSingleton<ISearchTitlesGateway>(koha);
            services.AddSingleton<IGetTitleGateway>(koha);
            services.AddSingleton<IAddCopyGateway>(koha);
            services.AddSingleton<IFindCatalogueEntryGateway>(koha);
        });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static Task<HttpResponseMessage> GetAsync(ApiTestHostFactory factory, string path) =>
        factory.CreateStaffClient().GetAsync(path, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string path, string body) =>
        SendAsync(factory, HttpMethod.Post, path, body, "application/json");

    private static async Task<HttpResponseMessage> SendAsync(
        ApiTestHostFactory factory,
        HttpMethod method,
        string path,
        string? body,
        string? contentType)
    {
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(method, path) { Content = content };
        return await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task AssertJsonAsync(HttpResponseMessage response, HttpStatusCode status, string expected)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), body), body?.ToJsonString());
    }
}
