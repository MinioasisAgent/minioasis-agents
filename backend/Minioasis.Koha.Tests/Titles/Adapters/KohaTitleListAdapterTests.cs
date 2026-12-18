using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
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

        Assert.Equal([new CatalogueValue("BK", "Book"), new CatalogueValue("MAG", null)], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/item_types?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Reads_every_value_of_lang_with_per_page_minus_1()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Languages)));

        var result = await ListAsync(host, "languages");

        Assert.Equal([new CatalogueValue("chi", "Chinese"), new CatalogueValue("eng", "")], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/authorised_value_categories/LANG/authorised_values?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task An_empty_list_is_listed(string list)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        Assert.Empty(await ListAsync(host, list));
    }

    public static TheoryData<string, string, Func<HttpResponseMessage>, string> FailedAnswers()
    {
        var answers = new (string Name, Func<HttpResponseMessage> Answer, string Code)[]
        {
            ("503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable"),
            ("404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x","error_code":"not_found"}"""), "koha.invalid_response"),
            ("200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response"),
            ("200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response"),
            ("entry without code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"description":"Book"}]"""), "koha.invalid_response"),
            ("entry with empty code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"item_type_id":"","value":"","description":"Book"}]"""), "koha.invalid_response"),
        };
        var data = new TheoryData<string, string, Func<HttpResponseMessage>, string>();
        foreach (var list in new[] { "material types", "languages" })
        {
            foreach (var (name, answer, code) in answers)
            {
                data.Add(list, name, answer, code);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(
        string list,
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host, list));

        Assert.True(code == failure.Failure.Code, $"{list}, {name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<CatalogueValue>> Start(KohaTestHost host, string list, CancellationToken cancellationToken) =>
        list == "languages"
            ? host.Resolve<IListLanguagesGateway>().ListLanguagesAsync(cancellationToken)
            : host.Resolve<IListMaterialTypesGateway>().ListMaterialTypesAsync(cancellationToken);

    private static Task<IReadOnlyList<CatalogueValue>> ListAsync(KohaTestHost host, string list) =>
        Start(host, list, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
