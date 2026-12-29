using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Reservations.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.Titles.TestDoubles;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Titles.Endpoints;

/// <summary>
/// <c>searchTitles</c> of brief 010 through the real endpoint, mapper, and use case, with only the gateways replaced
/// (TS-005).
/// </summary>
public sealed class SearchTitleEndpointsTests
{
    private const string SearchRoute = "/api/v1/titles/search";

    [Fact]
    public async Task Returns_200_with_has_more_and_each_title_and_the_words_and_the_page_reach_koha()
    {
        var koha = new FakeTitleGateways
        {
            Reservations = [new(FakeReservationGateways.Reservation(36) with { ItemId = 1011 }, null)],
        };
        koha.SearchResults.Enqueue(
        [
            new FoundTitle(
                FakeTitleGateways.Title(42),
                "The Little Prince",
                "Saint-Exupéry",
                "9780156012195",
                "BK",
                [
                    new(FakeReservationGateways.Copy(1010, checkedOut: false), new(7, new DateOnly(2026, 12, 11))),
                    new(FakeReservationGateways.Copy(1011, checkedOut: false), new(0, null)),
                ],
                new DateTimeOffset(2026, 12, 10, 14, 5, 31, TimeSpan.FromHours(8))),
            new FoundTitle(FakeTitleGateways.Title(41), null, null, null, null, [], null),
        ]);
        koha.SearchResults.Enqueue([new FoundTitle(FakeTitleGateways.Title(7), null, null, null, null, [], null)]);
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"  little 978-0 ","page":3,"pageSize":2}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "hasMore": true,
                  "titles": [
                    { "id": "42", "title": "The Little Prince", "author": "Saint-Exupéry", "isbn": "9780156012195",
                      "materialTypeName": "Book", "copyCount": 2, "onShelfCount": 1, "lastModified": "2026-12-10T14:05:31+08:00",
                      "checkoutCount": 7, "lastCheckout": "2026-12-11" },
                    { "id": "41", "title": null, "author": null, "isbn": null, "materialTypeName": null, "copyCount": 0, "onShelfCount": 0,
                      "lastModified": null, "checkoutCount": 0, "lastCheckout": null }
                  ]
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal(["listMaterialTypes", "searchTitles", "searchTitles", "listReservations"], koha.Calls);
        var searches = koha.Searches.ToArray();
        Assert.Equal([new("little", "little", "little"), new TitleSearch.Word("978-0", "9780", "978-0")], searches[0].Search.Words);
        Assert.Equal([(3, 2), (7, 1)], searches.Select(call => (call.Page.Number, call.Page.Size)));
    }

    [Fact]
    public async Task Rule_7_masks_a_failed_read_of_the_reservations()
    {
        var koha = new FakeTitleGateways { ReservationsFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"prince","page":1,"pageSize":20}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
    }

    public static TheoryData<string, string?, string?> RefusedBodies => new()
    {
        { "text missing", """{"page":1,"pageSize":20}""", "application/json" },
        { "pageSize missing", """{"text":"tan","page":1}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(RefusedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SearchRoute) { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Fact]
    public async Task Rule_1_returns_400_invalid_search_for_more_than_100_characters_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":" {{new string('a', 101)}} ","page":1,"pageSize":20}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "titles.invalid_search",
            "Invalid search",
            "Type at most 100 characters.");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Rule_2_returns_400_invalid_page_without_calling_koha(int page, int pageSize)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":"tan","page":{{page}},"pageSize":{{pageSize}}}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "titles.invalid_page",
            "Invalid page",
            "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"text":"tan","page":1,"pageSize":20}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Briefs_025_032_048_and_050_every_field_of_advanced_reaches_the_advanced_search_of_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """
            {"text":"","page":1,"pageSize":20,"advanced":{
              "title":"prince","author":"saint","isbn":"978-0","issn":"03764583","publisher":"聯","series":"詩","tag":"o","languageId":"may","materialTypeId":"BK",
              "dateAddedFrom":"2026-12-01","dateAddedTo":null,"copyBarcode":"B2","copyShelfMark":"823","copySource":"fair",
              "copyStatus":"not_for_loan"}}
            """);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(koha.Searches);
        Assert.Equal(
            ["searchList Publishers 聯", "searchList Series 詩", "searchList Tags o", "searchList Sources fair", "listMaterialTypes", "searchTitlesAdvanced", "listReservations"],
            koha.Calls);
        var search = Assert.Single(koha.AdvancedSearches).Search;
        Assert.Equal(["prince", "saint", "9780", "0376-4583", "B2", "823"], search.Texts.Select(text => Assert.Single(text.Words)));
        Assert.Equal(["5", "31", "41", "8"], search.ListEntries.Select(list => string.Join(',', list.EntryIds)));
        Assert.Equal("may", search.LanguageId);
        Assert.Equal(("BK", (DateOnly?)new DateOnly(2026, 12, 1), (DateOnly?)null), (search.MaterialTypeId, search.DateAdded.From, search.DateAdded.To));
        Assert.Equal(CopyStatusFilter.NotForLoan, search.CopyStatus);
    }

    public static TheoryData<string, string> RefusedAdvancedBodies => new()
    {
        { "a field the contract does not name", """{"text":"","page":1,"pageSize":20,"advanced":{"subject":"cats"}}""" },
        { "a date that is not YYYY-MM-DD", """{"text":"","page":1,"pageSize":20,"advanced":{"dateAddedTo":"2026-12-1"}}""" },
        { "a copy status outside the contract", """{"text":"","page":1,"pageSize":20,"advanced":{"copyStatus":"available"}}""" },
        { "advanced with a text", """{"text":"prince","page":1,"pageSize":20,"advanced":{}}""" },
    };

    [Theory]
    [MemberData(nameof(RefusedAdvancedBodies))]
    public async Task Brief_025_returns_400_invalid_request_for_each_refused_advanced_without_calling_koha(string name, string body)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Fact]
    public async Task Brief_050_rule_4_returns_400_invalid_search_for_a_language_outside_the_three_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"","page":1,"pageSize":20,"advanced":{"languageId":"jpn"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_search", "Invalid search", "Type at most 100 characters.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Brief_025_returns_400_invalid_search_for_a_field_of_more_than_100_characters()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$$"""{"text":"","page":1,"pageSize":20,"advanced":{"copyShelfMark":"{{{new string('a', 101)}}}"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_search", "Invalid search", "Type at most 100 characters.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Brief_025_returns_400_invalid_date_range_for_a_date_added_from_after_its_to()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"","page":1,"pageSize":20,"advanced":{"dateAddedFrom":"2026-12-02","dateAddedTo":"2026-12-01"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_date_range", "Invalid search", "The first date must not be after the second.");
        Assert.Empty(koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeTitleGateways koha) =>
        new(services =>
        {
            services.RemoveAll<IListMaterialTypesGateway>();
            services.RemoveAll<ISearchTitlesGateway>();
            services.RemoveAll<ISearchCatalogueListGateway>();
            services.RemoveAll<IListReservationsToFetchGateway>();
            services.AddSingleton<IListMaterialTypesGateway>(koha);
            services.AddSingleton<ISearchTitlesGateway>(koha);
            services.AddSingleton<ISearchCatalogueListGateway>(koha);
            services.AddSingleton<IListReservationsToFetchGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body) =>
        factory.CreateStaffClient().PostAsync(SearchRoute, new StringContent(body, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
}
