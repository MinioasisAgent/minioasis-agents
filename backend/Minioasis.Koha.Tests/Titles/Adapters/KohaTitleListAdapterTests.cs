using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary>
/// <see cref="Koha.Titles.Adapters.KohaListMaterialTypesAdapter"/>, which reads the list of material types of brief 013,
/// part 3. Brief 050 removed the read of the languages.
/// </summary>
public sealed class KohaTitleListAdapterTests
{
    private const string ItemTypes = """
        [
          {"automatic_checkin":false,"bookable":false,"description":"Book","item_type_id":"BK","not_for_loan_status":false,"parent_type":null,"rentalcharge":null},
          {"description":null,"item_type_id":"MAG"}
        ]
        """;

    [Fact]
    public async Task Reads_every_item_type_with_per_page_minus_1()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, ItemTypes)));

        var result = await ListAsync(host);

        Assert.Equal([new CatalogueValue("BK", "Book"), new CatalogueValue("MAG", null)], result);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/item_types?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task An_empty_list_is_listed()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        Assert.Empty(await ListAsync(host));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers()
    {
        var answers = new (string Name, Func<HttpResponseMessage> Answer, string Code)[]
        {
            ("503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable"),
            ("404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x","error_code":"not_found"}"""), "koha.invalid_response"),
            ("200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response"),
            ("200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response"),
            ("entry without code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"description":"Book"}]"""), "koha.invalid_response"),
            ("entry with empty code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"item_type_id":"","description":"Book"}]"""), "koha.invalid_response"),
        };
        var data = new TheoryData<string, Func<HttpResponseMessage>, string>();
        foreach (var (name, answer, code) in answers)
        {
            data.Add(name, answer, code);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<CatalogueValue>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListMaterialTypesGateway>().ListMaterialTypesAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
