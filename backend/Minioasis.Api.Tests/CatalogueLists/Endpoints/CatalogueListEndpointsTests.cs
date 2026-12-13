using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.CatalogueLists.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.CatalogueLists.Endpoints;

/// <summary>
/// The six routes of brief 026, part 3, and the four of brief 032, part 3, through the real endpoints, mapper, and use
/// cases, with only the gateways replaced (TS-005).
/// </summary>
public sealed class CatalogueListEndpointsTests
{
    [Theory]
    [InlineData("publishers", "Publishers")]
    [InlineData("sources", "Sources")]
    [InlineData("series", "Series")]
    [InlineData("tags", "Tags")]
    public async Task A_search_answers_200_with_the_page_and_the_route_and_body_reach_koha(string path, string list)
    {
        var koha = new FakeCatalogueListGateways
        {
            SearchResult = SearchCatalogueListGatewayResult.Listed(42, [new(12, "Sunrise Press"), new(7, "聯經")]),
        };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, $"/api/v1/{path}/search", """{"text":" sun  press ","page":2,"pageSize":20,"other":1}""");

        await AssertJsonAsync(
            response,
            HttpStatusCode.OK,
            """{ "total": 42, "entries": [ { "id": "12", "name": "Sunrise Press" }, { "id": "7", "name": "聯經" } ] }""");
        Assert.Equal([$"search {list} [sun, press] 2 20"], koha.Calls);
    }

    public static TheoryData<string?, string?, string, string, string> InvalidSearches => new()
    {
        { null, null, "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"text":"","page":1,"pageSize":20}""", "text/plain", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"page":1,"pageSize":20}""", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"text":"","page":"1","pageSize":20}""", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { $$"""{"text":"{{new string('a', 101)}}","page":1,"pageSize":20}""", "application/json", "catalogue_lists.invalid_search", "Invalid search", "Type at most 100 characters." },
        { """{"text":"","page":0,"pageSize":20}""", "application/json", "catalogue_lists.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100." },
        { """{"text":"","page":1,"pageSize":101}""", "application/json", "catalogue_lists.invalid_page", "Invalid page", "The page must be at least 1, and the page size from 1 to 100." },
    };

    [Theory]
    [MemberData(nameof(InvalidSearches))]
    public async Task Rule_1_an_invalid_search_answers_400_with_its_text_without_calling_koha(
        string? body,
        string? contentType,
        string code,
        string title,
        string detail)
    {
        var koha = new FakeCatalogueListGateways();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/sources/search", body, contentType);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("publishers", "Publishers")]
    [InlineData("sources", "Sources")]
    [InlineData("series", "Series")]
    [InlineData("tags", "Tags")]
    public async Task An_add_answers_201_with_the_new_entry_and_the_trimmed_name_reaches_koha(string path, string list)
    {
        var koha = new FakeCatalogueListGateways { AddResult = AddCatalogueEntryGatewayResult.Added(12) };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, $"/api/v1/{path}", """{"name":" 誠品書店 ","other":1}""");

        await AssertJsonAsync(response, HttpStatusCode.Created, """{ "id": "12", "name": "誠品書店" }""");
        Assert.Equal([$"find {list} 誠品書店", $"add {list} 誠品書店"], koha.Calls);
    }

    public static TheoryData<string?, string?, string, string, string> InvalidEntries => new()
    {
        { null, null, "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"name":"A"}""", "text/plain", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """["A"]""", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { "{}", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"name":null}""", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"name":5}""", "application/json", "catalogue_lists.invalid_request", "Invalid request", "The request must be a JSON object." },
        { """{"name":"  "}""", "application/json", "catalogue_lists.invalid_name", "Invalid name", "The name must have from 1 to 255 characters." },
        { $$"""{"name":"{{new string('n', 256)}}"}""", "application/json", "catalogue_lists.invalid_name", "Invalid name", "The name must have from 1 to 255 characters." },
    };

    [Theory]
    [MemberData(nameof(InvalidEntries))]
    public async Task Rule_2_an_invalid_entry_answers_400_with_its_text_without_calling_koha(
        string? body,
        string? contentType,
        string code,
        string title,
        string detail)
    {
        var koha = new FakeCatalogueListGateways();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/publishers", body, contentType);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_3_a_name_already_in_the_list_answers_409_with_the_name_and_nothing_is_written()
    {
        var koha = new FakeCatalogueListGateways
        {
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(12, "Sunrise Press")]),
        };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/publishers", """{"name":" sunrise PRESS "}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.Conflict,
            "catalogue_lists.name_in_use",
            "Name already in the list",
            "sunrise PRESS is already in the list.");
        Assert.Equal(["find Publishers sunrise PRESS"], koha.Calls);
    }

    [Theory]
    [InlineData("publishers", CatalogueList.Publishers)]
    [InlineData("sources", CatalogueList.Sources)]
    public async Task A_removal_answers_204_without_a_body_and_the_route_value_reaches_koha(string path, CatalogueList list)
    {
        var koha = new FakeCatalogueListGateways { ReadResult = ReadCatalogueEntryGatewayResult.Found(list) };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Delete, $"/api/v1/{path}/12");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(["read 12", "delete 12"], koha.Calls);
    }

    [Theory]
    [InlineData("series")]
    [InlineData("tags")]
    public async Task Brief_032_the_series_and_tag_lists_have_no_removal_route(string path)
    {
        var koha = new FakeCatalogueListGateways { ReadResult = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Series) };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Delete, $"/api/v1/{path}/12");

        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, response.StatusCode.ToString());
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("012")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task An_invalid_identifier_answers_400_without_calling_koha(string id)
    {
        var koha = new FakeCatalogueListGateways();
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Delete, $"/api/v1/sources/{id}");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "catalogue_lists.invalid_identifier",
            "Invalid identifier",
            "The identifier must be a valid positive identifier.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_4_removing_a_publisher_through_the_source_route_answers_404_and_deletes_nothing()
    {
        var koha = new FakeCatalogueListGateways { ReadResult = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Publishers) };
        await using var factory = HostWith(koha);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/sources/12");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "catalogue_lists.not_found", "Entry not found", "This entry was already removed.");
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Fact]
    public async Task A_koha_failure_is_masked_on_every_route()
    {
        var koha = new FakeCatalogueListGateways
        {
            SearchResult = SearchCatalogueListGatewayResult.Failed(ListOutcome.Unavailable),
            AddResult = AddCatalogueEntryGatewayResult.Failed(AddCatalogueEntryOutcome.InvalidResponse),
            ReadResult = ReadCatalogueEntryGatewayResult.Failed(ReadCatalogueEntryOutcome.AuthenticationFailed),
        };
        await using var factory = HostWith(koha);

        using var search = await SendAsync(factory, HttpMethod.Post, "/api/v1/publishers/search", """{"text":"","page":1,"pageSize":20}""");
        using var add = await SendAsync(factory, HttpMethod.Post, "/api/v1/publishers", """{"name":"A"}""");
        using var remove = await SendAsync(factory, HttpMethod.Delete, "/api/v1/publishers/12");
        using var series = await SendAsync(factory, HttpMethod.Post, "/api/v1/series/search", """{"text":"","page":1,"pageSize":20}""");
        using var tag = await SendAsync(factory, HttpMethod.Post, "/api/v1/tags", """{"name":"A"}""");

        await ProblemAssert.IsMaskedAsync(search, HttpStatusCode.ServiceUnavailable);
        await ProblemAssert.IsMaskedAsync(add, HttpStatusCode.BadGateway);
        await ProblemAssert.IsMaskedAsync(remove, HttpStatusCode.InternalServerError);
        await ProblemAssert.IsMaskedAsync(series, HttpStatusCode.ServiceUnavailable);
        await ProblemAssert.IsMaskedAsync(tag, HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Refuses_every_route_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeCatalogueListGateways();
        await using var factory = HostWith(koha);
        using var client = factory.CreateClient();
        var cancellation = TestContext.Current.CancellationToken;

        using var search = await client.PostAsync("/api/v1/publishers/search", Json("""{"text":"","page":1,"pageSize":20}"""), cancellation);
        using var add = await client.PostAsync("/api/v1/sources", Json("""{"name":"A"}"""), cancellation);
        using var remove = await client.DeleteAsync("/api/v1/sources/12", cancellation);
        using var series = await client.PostAsync("/api/v1/series/search", Json("""{"text":"","page":1,"pageSize":20}"""), cancellation);
        using var tag = await client.PostAsync("/api/v1/tags", Json("""{"name":"A"}"""), cancellation);

        Assert.All([search, add, remove, series, tag], response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.Empty(koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeCatalogueListGateways koha) =>
        new(services =>
        {
            services.RemoveAll<ISearchCatalogueListGateway>();
            services.RemoveAll<IFindCatalogueEntryGateway>();
            services.RemoveAll<IAddCatalogueEntryGateway>();
            services.RemoveAll<IDeleteCatalogueEntryGateway>();
            services.AddSingleton<ISearchCatalogueListGateway>(koha);
            services.AddSingleton<IFindCatalogueEntryGateway>(koha);
            services.AddSingleton<IAddCatalogueEntryGateway>(koha);
            services.AddSingleton<IDeleteCatalogueEntryGateway>(koha);
        });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<HttpResponseMessage> SendAsync(
        ApiTestHostFactory factory,
        HttpMethod method,
        string path,
        string? body = null,
        string? contentType = "application/json")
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
