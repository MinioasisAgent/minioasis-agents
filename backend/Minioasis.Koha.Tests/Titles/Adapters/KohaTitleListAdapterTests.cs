using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary>
/// <see cref="Koha.Titles.Adapters.KohaListMaterialTypesAdapter"/> and
/// <see cref="Koha.Titles.Adapters.KohaListLanguagesAdapter"/>, which read the two lists of brief 013, part 3.
/// </summary>
public sealed class KohaTitleListAdapterTests
{
    private const string ItemTypes = """
        [
          {"automatic_checkin":false,"bookable":false,"description":"Book","item_type_id":"BK","not_for_loan_status":false,"parent_type":null,"rentalcharge":null},
          {"description":null,"item_type_id":"MAG"}
        ]
        """;

    private const string Languages = """
        [
          {"authorised_value_id":360,"category_name":"LANG","description":"Chinese","image_url":null,"opac_description":"Chinese","value":"chi"},
          {"authorised_value_id":361,"category_name":"LANG","description":"","value":"eng"}
        ]
        """;

    public static TheoryData<string> Lists => ["material types", "languages"];

    [Fact]
    public async Task Reads_every_item_type_with_per_page_minus_1()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, ItemTypes)));

        var result = await ListAsync(host, "material types");

        Assert.Equal([new CatalogueValue("BK", "Book"), new CatalogueValue("MAG", null)], result.Entries);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/item_types?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Reads_every_value_of_lang_with_per_page_minus_1()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Languages)));

        var result = await ListAsync(host, "languages");

        Assert.Equal([new CatalogueValue("chi", "Chinese"), new CatalogueValue("eng", "")], result.Entries);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/authorised_value_categories/LANG/authorised_values?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task An_empty_list_is_listed(string list)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        var result = await ListAsync(host, list);

        Assert.True(result.IsListed);
        Assert.Empty(result.Entries);
    }

    public static TheoryData<string, string, Func<HttpResponseMessage>, ListOutcome> KohaAnswers()
    {
        var answers = new (string Name, Func<HttpResponseMessage> Answer, ListOutcome Outcome)[]
        {
            ("401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed),
            ("403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed),
            ("429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ListOutcome.Unavailable),
            ("500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x","error_code":"internal_server_error"}"""), ListOutcome.Unavailable),
            ("503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListOutcome.Unavailable),
            ("cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, "[{"), ListOutcome.Unavailable),
            ("404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x","error_code":"not_found"}"""), ListOutcome.InvalidResponse),
            ("301", () => KohaResponses.Redirect(), ListOutcome.InvalidResponse),
            ("200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), ListOutcome.InvalidResponse),
            ("200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), ListOutcome.InvalidResponse),
            ("entry without code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"description":"Book"}]"""), ListOutcome.InvalidResponse),
            ("entry with empty code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"item_type_id":"","value":"","description":"Book"}]"""), ListOutcome.InvalidResponse),
        };
        var data = new TheoryData<string, string, Func<HttpResponseMessage>, ListOutcome>();
        foreach (var list in new[] { "material types", "languages" })
        {
            foreach (var (name, answer, outcome) in answers)
            {
                data.Add(list, name, answer, outcome);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(
        string list,
        string name,
        Func<HttpResponseMessage> answer,
        ListOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ListAsync(host, list);

        Assert.True(expected == result.Outcome, $"{list}, {name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task A_connection_failure_is_unavailable(string list)
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await ListAsync(host, list)).Outcome);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task The_deadline_expiring_is_unavailable(string list)
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "[]");
        });

        var pending = Start(host, list, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task No_token_is_an_authentication_failure(string list)
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        Assert.Equal(ListOutcome.AuthenticationFailed, (await ListAsync(host, list)).Outcome);
        Assert.Empty(host.Api.Requests);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ListGatewayResult<CatalogueValue>> Start(KohaTestHost host, string list, CancellationToken cancellationToken) =>
        list == "languages"
            ? host.Resolve<IListLanguagesGateway>().ListLanguagesAsync(cancellationToken)
            : host.Resolve<IListMaterialTypesGateway>().ListMaterialTypesAsync(cancellationToken);

    private static Task<ListGatewayResult<CatalogueValue>> ListAsync(KohaTestHost host, string list) =>
        Start(host, list, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
