using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Creates the patron category of a new patron type in Koha (<c>addCategory</c>), and translates Koha's answer (brief
/// 004, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated <c>Patron_category</c> type
/// would also send each of its other properties with a default value, and brief 004, part 3, allows exactly five
/// fields (brief 004, part 7), to which brief 030, rule 1, adds the deposit as <c>no_issues_charge</c>. The path, the method, and the header come from <c>addCategory</c> in
/// <c>contracts/patron_categories.openapi.json</c> (EX-001). Only <c>patron_category_id</c> is read from the answer,
/// because no value of the answer of <c>addPatronType</c> is taken from Koha (brief 004, part 3).
/// </remarks>
internal sealed class KohaAddPatronCategoryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddPatronCategoryAdapter> logger) : IAddPatronCategoryGateway
{
    private const string CategoriesPath = "patron_categories";

    /// <summary>Koha's category type "Adult" (brief 004, part 4).</summary>
    private const string AdultCategoryType = "A";

    private const int Created = 201;

    /// <summary>
    /// Sends <c>POST /patron_categories</c> exactly one time (EX-010), with exactly the five fields of brief 004, part 3,
    /// "What Minioasis sends to Koha", and the deposit (brief 030, rule 1). The bearer handler never repeats a request
    /// other than a GET. A 201 must be a JSON object whose <c>patron_category_id</c> is the code that was sent,
    /// compared exactly.
    /// </summary>
    public async Task AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["patron_category_id"] = code,
            ["name"] = patronType.Name,
            ["enrolment_fee"] = patronType.EnrolmentFee,
            ["enrolment_period"] = patronType.MembershipMonths,
            ["category_type"] = AdultCategoryType,
            ["no_issues_charge"] = patronType.Deposit,
        };
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, CategoriesPath))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status != Created)
        {
            var errorCode = answer?.RootElement is { ValueKind: JsonValueKind.Object } error
                && error.TryGetProperty("error_code", out var value)
                && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            throw KohaFailures.Status(logger, Operation(code), status, KohaErrorCodeLogFilter.Filter(errorCode));
        }

        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } category
            || !category.TryGetProperty("patron_category_id", out var id)
            || id.ValueKind != JsonValueKind.String
            || id.GetString() != code)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation(code), status);
        }
    }

    private static string Operation(string code) => $"addCategory for patron type {code}";
}
