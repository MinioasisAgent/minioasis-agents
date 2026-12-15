using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Patrons.TestDoubles;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Api.Tests.Patrons.Endpoints;

public sealed class SearchPatronEndpointsTests
{
    private const string SearchRoute = "/api/v1/patrons/search";

    [Fact]
    public async Task Returns_200_with_the_total_and_each_patron_and_the_trimmed_text_and_the_page_reach_koha_without_staff_categories()
    {
        var koha = new FakePatronGateways
        {
            Search = SearchPatronsGatewayResult.Listed(
                73,
                [
                    new FoundPatron("42", "1043", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "M3", PatronGender.Female, "2026-12-05", "2027-12-04", Expired: false, "Pays in cash"),
                    new FoundPatron("43", null, null, null, null, null, null, "NONE", PatronGender.Male, null, null, Expired: true, null),
                    new FoundPatron("44", null, null, null, null, null, null, "NONE", null, null, null, Expired: false, null),
                ]),
        };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"  tan mei  ","page":3,"pageSize":25,"other":1}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                {
                  "total": 73,
                  "patrons": [
                    { "id": "42", "cardNumber": "1043", "firstName": "Mei Ling", "lastName": "Tan", "chineseName": "陈美玲",
                      "ic": "900101011234", "mobile": "012-345 6789", "patronTypeName": "Patron 3", "gender": "female",
                      "dateEnrolled": "2026-12-05", "expiryDate": "2027-12-04", "expired": false, "note": "Pays in cash", "state": "active" },
                    { "id": "43", "cardNumber": null, "firstName": null, "lastName": null, "chineseName": null, "ic": null,
                      "mobile": null, "patronTypeName": "NONE", "gender": "male", "dateEnrolled": null, "expiryDate": null,
                      "expired": true, "note": null, "state": "suspended" },
                    { "id": "44", "cardNumber": null, "firstName": null, "lastName": null, "chineseName": null, "ic": null,
                      "mobile": null, "patronTypeName": "NONE", "gender": null, "dateEnrolled": null, "expiryDate": null,
                      "expired": false, "note": null, "state": "active" }
                  ]
                }
                """),
            body), body?.ToJsonString());
        Assert.Equal("tan mei", koha.LastSearch!.Text);
        Assert.Equal(["STAFF"], koha.LastExcludedCategoryCodes);
        Assert.Equal(PatronOrder.ByName, koha.LastOrder);
        Assert.Equal((3, 25), (koha.LastPage!.Number, koha.LastPage.Size));
    }

    [Fact]
    public async Task Rule_016_1_and_3_an_empty_text_lists_every_patron_newest_first()
    {
        var koha = new FakePatronGateways { Search = SearchPatronsGatewayResult.Listed(240, []) };
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"  ","page":13,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.Equal(240, body["total"]!.GetValue<int>());
        Assert.Empty(body["patrons"]!.AsArray());
        Assert.True(koha.LastSearch!.MatchesEveryPatron);
        Assert.Equal(PatronOrder.NewestFirst, koha.LastOrder);
        Assert.Equal(["STAFF"], koha.LastExcludedCategoryCodes);
    }

    public static TheoryData<string, string?, string?> MalformedBodies => new()
    {
        { "no body", null, null },
        { "array", "[]", "application/json" },
        { "not JSON", "text=tan", "application/json" },
        { "text/plain", """{"text":"tan","page":1,"pageSize":20}""", "text/plain" },
        { "text missing", """{"query":"tan","page":1,"pageSize":20}""", "application/json" },
        { "text null", """{"text":null,"page":1,"pageSize":20}""", "application/json" },
        { "text number", """{"text":219,"page":1,"pageSize":20}""", "application/json" },
        { "text unpaired surrogate", """{"text":"tan\ud800","page":1,"pageSize":20}""", "application/json" },
        { "page missing", """{"text":"tan","pageSize":20}""", "application/json" },
        { "pageSize missing", """{"text":"tan","page":1}""", "application/json" },
        { "page a string", """{"text":"tan","page":"1","pageSize":20}""", "application/json" },
        { "page null", """{"text":"tan","page":null,"pageSize":20}""", "application/json" },
        { "pageSize a fraction", """{"text":"tan","page":1,"pageSize":20.5}""", "application/json" },
    };

    [Theory]
    [MemberData(nameof(MalformedBodies))]
    public async Task Returns_400_invalid_request_without_calling_koha(string name, string? body, string? contentType)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        using var content = body is null ? null : new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        if (content is not null && contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SearchRoute) { Content = content };
        using var response = await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_request",
            "Invalid request",
            "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Fact]
    public async Task Rule_016_1_returns_400_invalid_search_for_more_than_100_characters_without_calling_koha()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":" {{new string('a', 101)}} ","page":1,"pageSize":20}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_search",
            "Invalid search",
            "Type at most 100 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Rule_016_2_returns_400_invalid_page_without_calling_koha(int page, int pageSize)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$"""{"text":"tan","page":{{page}},"pageSize":{{pageSize}}}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "patrons.invalid_page",
            "Invalid page",
            "The page must be at least 1, and the page size from 1 to 100.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, HttpStatusCode.InternalServerError)]
    [InlineData(ListOutcome.InvalidResponse, HttpStatusCode.BadGateway)]
    [InlineData(ListOutcome.Unavailable, HttpStatusCode.ServiceUnavailable)]
    public async Task Rule_006_7_masks_each_koha_failure_of_either_read_and_logs_the_operation(ListOutcome outcome, HttpStatusCode status)
    {
        await using var categories = HostWith(new FakePatronGateways { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) });
        await using var search = HostWith(new FakePatronGateways { Search = SearchPatronsGatewayResult.Failed(outcome) });

        foreach (var factory in new[] { categories, search })
        {
            using var response = await PostAsync(factory, """{"text":"tan","page":1,"pageSize":20}""");

            await ProblemAssert.IsMaskedAsync(response, status);
            Assert.Contains(factory.Logs.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("patrons.search", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Refuses_a_request_without_staff_sign_in_without_calling_koha()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);
        using var content = new StringContent("""{"text":"tan","page":1,"pageSize":20}""", Encoding.UTF8, "application/json");

        using var response = await factory.CreateClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Logs_neither_the_search_text_nor_a_field_of_a_patron_on_success_or_failure()
    {
        var found = new FakePatronGateways
        {
            Search = SearchPatronsGatewayResult.Listed(1, [new FoundPatron("42", "88123456789012", "FirstZqx06", "LastZqx06", "ChineseZqx06", "ICZqx06", "PhoneZqx06", "M3", PatronGender.Female, "2090-01-02", "2091-03-17", false, "NoteZqx06")]),
        };
        await using var success = HostWith(found);
        await using var failure = HostWith(new FakePatronGateways { Search = SearchPatronsGatewayResult.Failed(ListOutcome.Unavailable) });

        using var ok = await PostAsync(success, """{"text":"SearchZqx06","page":1,"pageSize":20}""");
        using var masked = await PostAsync(failure, """{"text":"SearchZqx06","page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, masked.StatusCode);
        var text = string.Join('\n', success.Logs.Entries.Concat(failure.Logs.Entries).Select(entry =>
            string.Join('\n', [entry.Message, .. entry.Values.Select(pair => $"{pair.Key}={pair.Value}"), entry.Exception?.ToString()])));
        Assert.DoesNotContain("Zqx06", text, StringComparison.Ordinal);
        Assert.DoesNotContain("88123456789012", text, StringComparison.Ordinal);
        Assert.DoesNotContain("2091-03-17", text, StringComparison.Ordinal);
        Assert.DoesNotContain("2090-01-02", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Brief_025_every_field_of_advanced_reaches_the_advanced_search_of_koha()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """
            {"text":" ","page":2,"pageSize":10,"advanced":{
              "cardNumber":"0219","firstName":"mei","lastName":"tan","chineseName":"美玲","ic":"9001","mobile":"345",
              "email":"tan@","addressLine1":"Jalan","addressLine2":"Taman","city":"Ipoh","state":"Perak","postcode":"301",
              "country":"Malaysia","note":"cash","patronTypeId":"FREE","gender":"female",
              "dateEnrolledFrom":"2026-01-01","dateEnrolledTo":"2026-12-31","expiryDateFrom":null,"expiryDateTo":"2027-06-30"}}
            """);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var search = koha.LastAdvancedSearch!;
        Assert.Null(koha.LastSearch);
        Assert.Equal("219", search.CardNumber);
        Assert.Equal(
            ["mei", "tan", "美玲", "9001", "345", "tan@", "Jalan", "Taman", "Ipoh", "Perak", "301", "Malaysia", "cash"],
            search.Texts.Select(text => Assert.Single(text.Words)));
        Assert.Equal(("FREE", PatronGender.Female), (search.PatronTypeId, search.Gender));
        Assert.Equal((new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)), (search.DateEnrolled.From!.Value, search.DateEnrolled.To!.Value));
        Assert.Equal(((DateOnly?)null, (DateOnly?)new DateOnly(2027, 6, 30)), (search.ExpiryDate.From, search.ExpiryDate.To));
        Assert.Equal((PatronOrder.ByName, 2, 10), (koha.LastOrder, koha.LastPage!.Number, koha.LastPage.Size));
    }

    [Fact]
    public async Task Brief_025_advanced_null_is_the_simple_search()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, """{"text":"tan","page":1,"pageSize":20,"advanced":null}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("tan", koha.LastSearch!.Text);
        Assert.Null(koha.LastAdvancedSearch);
    }

    public static TheoryData<string, string> MalformedAdvancedBodies => new()
    {
        { "advanced a string", """{"text":"","page":1,"pageSize":20,"advanced":"tan"}""" },
        { "advanced an array", """{"text":"","page":1,"pageSize":20,"advanced":[]}""" },
        { "a field the contract does not name", """{"text":"","page":1,"pageSize":20,"advanced":{"surname":"tan"}}""" },
        { "a field of the wrong type", """{"text":"","page":1,"pageSize":20,"advanced":{"postcode":30100}}""" },
        { "a date that is not YYYY-MM-DD", """{"text":"","page":1,"pageSize":20,"advanced":{"dateEnrolledFrom":"1/12/2026"}}""" },
        { "a gender outside the contract", """{"text":"","page":1,"pageSize":20,"advanced":{"gender":"F"}}""" },
        { "advanced with a text", """{"text":"tan","page":1,"pageSize":20,"advanced":{"city":"Ipoh"}}""" },
    };

    [Theory]
    [MemberData(nameof(MalformedAdvancedBodies))]
    public async Task Brief_025_returns_400_invalid_request_for_each_refused_advanced_without_calling_koha(string name, string body)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "patrons.invalid_request", "Invalid request", "The request must be a JSON object.");
        Assert.True(koha.Calls == 0, name);
    }

    [Fact]
    public async Task Brief_025_returns_400_invalid_search_for_a_field_of_more_than_100_characters()
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$$"""{"text":"","page":1,"pageSize":20,"advanced":{"note":"{{{new string('a', 101)}}}"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "patrons.invalid_search", "Invalid search", "Type at most 100 characters.");
        Assert.Equal(0, koha.Calls);
    }

    [Theory]
    [InlineData("dateEnrolled")]
    [InlineData("expiryDate")]
    public async Task Brief_025_returns_400_invalid_date_range_for_a_from_date_after_its_to_date(string pair)
    {
        var koha = new FakePatronGateways();
        await using var factory = HostWith(koha);

        using var response = await PostAsync(factory, $$$"""{"text":"","page":1,"pageSize":20,"advanced":{"{{{pair}}}From":"2026-12-02","{{{pair}}}To":"2026-12-01"}}""");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, "patrons.invalid_date_range", "Invalid search", "The first date must not be after the second.");
        Assert.Equal(0, koha.Calls);
    }

    [Fact]
    public async Task Brief_025_masks_a_koha_failure_of_an_advanced_search()
    {
        await using var factory = HostWith(new FakePatronGateways { Search = SearchPatronsGatewayResult.Failed(ListOutcome.InvalidResponse) });

        using var response = await PostAsync(factory, """{"text":"","page":1,"pageSize":20,"advanced":{"city":"Ipoh"}}""");

        await ProblemAssert.IsMaskedAsync(response, HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task Rule_036_2_a_patron_whose_late_books_reach_the_deposit_is_suspended_on_the_list()
    {
        var koha = new FakePatronGateways
        {
            Categories = ListGatewayResult<PatronCategory>.Listed([new PatronCategory("M3", "Patron 3", 0m, IsStaff: false, MembershipMonths: 12, Deposit: 50)]),
            Search = SearchPatronsGatewayResult.Listed(1,
            [
                new FoundPatron("42", "1043", "Mei Ling", "Tan", null, null, null, "M3", PatronGender.Female, "2026-12-05", "2027-12-04", Expired: false, null, Balance: 45m),
            ]),
        };
        var patron = PatronId.TryCreate(42, out var id) ? id : throw new InvalidOperationException();
        var standing = new FakeStandingGateways
        {
            FinePerDay = 1m,
            LateLoans = [new PatronLateLoan(patron, new LateLoan(FakeStandingGateways.DueDaysAgo(5), Price: null))],
        };
        await using var factory = HostWith(koha, standing);

        using var response = await PostAsync(factory, """{"text":"tan","page":1,"pageSize":20}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        Assert.Equal("suspended", body["patrons"]![0]!["state"]!.GetValue<string>());
    }

    private static ApiTestHostFactory HostWith(FakePatronGateways koha, FakeStandingGateways? standing = null) =>
        new(services =>
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.RemoveAll<ISearchPatronsGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(koha);
            services.AddSingleton<ISearchPatronsGateway>(koha);
            services.AddStanding(standing ?? new(), categories: false);
        });

    private static Task<HttpResponseMessage> PostAsync(ApiTestHostFactory factory, string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");
        return factory.CreateStaffClient().PostAsync(SearchRoute, content, TestContext.Current.CancellationToken);
    }
}
