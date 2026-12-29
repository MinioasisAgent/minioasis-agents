using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.Titles.TestDoubles;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Titles.Abstractions;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Titles.Endpoints;

/// <summary>
/// <c>countTitles</c> of brief 010, part 3, rule 6, through the real endpoint, mapper, and use case, with only the
/// gateways replaced (TS-005).
/// </summary>
public sealed class CountTitleEndpointsTests
{
    private const string CountRoute = "/api/v1/titles/count";

    [Fact]
    public async Task Returns_200_with_the_total_the_words_reach_koha_and_no_reservation_is_read()
    {
        var koha = new FakeTitleGateways { TitleCount = 1_284 };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"  little 978-0 "}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "total": 1284 }"""), body), body?.ToJsonString());
        Assert.All(koha.Calls, call => Assert.Equal("countTitles", call));
        Assert.All(koha.CountSearches, search => Assert.Equal(["little", "978-0"], search.Words.Select(word => word.Text)));
    }

    [Fact]
    public async Task Returns_200_with_the_total_of_an_advanced_search_and_0_when_a_list_field_matches_no_entry()
    {
        var koha = new FakeTitleGateways { TitleCount = 3 };
        await using var factory = HostWith(koha);

        using var counted = await PostAsync(factory, """{"text":"","advanced":{"title":"prince","publisher":"聯"}}""");
        using var none = await PostAsync(factory, """{"text":"","advanced":{"publisher":"nothing at all"}}""");

        Assert.Equal("""{"total":3}""", await counted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("""{"total":0}""", await none.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.All(koha.CountAdvancedSearches, search => Assert.Equal([5], Assert.Single(search.ListEntries).EntryIds));
        Assert.Equal("searchList Publishers nothing at all", koha.Calls[^1]);
    }

    public static TheoryData<string, string> RefusedBodies => new()
    {
        { "text missing", "{}" },
        { "text a number", """{"text":5}""" },
        { "a page", """{"text":"tan","page":1,"pageSize":20}""" },
        { "not an object", "[]" },
        { "a field of advanced the contract does not name", """{"text":"","advanced":{"subject":"cats"}}""" },
        { "a date that is not YYYY-MM-DD", """{"text":"","advanced":{"dateAddedTo":"2026-12-1"}}""" },
        { "advanced with a text", """{"text":"prince","advanced":{}}""" },
    };

    [Theory]
    [MemberData(nameof(RefusedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string body)
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, body);

        await ProblemAssert.IsInvalidRequestAsync(response);
        Assert.True(koha.Calls.Count == 0, name);
    }

    [Fact]
    public async Task Returns_400_invalid_search_for_more_than_100_characters_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":" {{new string('a', 101)}} "}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "titles.invalid_search",
            "Invalid search",
            "Type at most 100 characters.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Returns_400_invalid_date_range_for_a_date_added_from_after_its_to_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"","advanced":{"dateAddedFrom":"2026-12-02","dateAddedTo":"2026-12-01"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "titles.invalid_date_range", "Invalid search", "The first date must not be after the second.");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_6_4_masks_a_failed_read_of_koha()
    {
        var koha = new FakeTitleGateways { TitleCount = 100, CountFailure = KohaFailure.Unavailable() };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"prince"}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakeTitleGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"text":"tan"}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync(CountRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(koha.Calls);
    }

    private static ApiTestHostFactory HostWith(FakeTitleGateways koha) =>
        new(services =>
        {
            services.RemoveAll<ICountTitlesGateway>();
            services.RemoveAll<ISearchCatalogueListGateway>();
            services.RemoveAll<IListReservationsToFetchGateway>();
            services.AddSingleton<ICountTitlesGateway>(koha);
            services.AddSingleton<ISearchCatalogueListGateway>(koha);
            services.AddSingleton<IListReservationsToFetchGateway>(koha);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body) =>
        factory.CreateStaffClient().PostAsync(CountRoute, new StringContent(body, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
}
