using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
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
/// Creates the patron category of a new patron type in Koha (<c>addCategory</c>), and translates Koha's answer into
/// an outcome (brief 004, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated <c>Patron_category</c> type
/// would also send each of its other properties with a default value, and brief 004, part 3, allows exactly five
/// fields (brief 004, part 7), to which brief 030, rule 1, adds the deposit as <c>no_issues_charge</c>. The path, the method, and the header come from <c>addCategory</c> in
/// <c>contracts/patron_categories.openapi.json</c> (EX-001). Only <c>patron_category_id</c> is read from the answer,
/// because no value of the answer of <c>addPatronType</c> is taken from Koha (brief 004, part 3).
/// </remarks>
internal sealed partial class KohaAddPatronCategoryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddPatronCategoryAdapter> logger) : IAddPatronCategoryGateway
{
    private const string CategoriesPath = "patron_categories";

    /// <summary>Koha's category type "Adult" (brief 004, part 4).</summary>
    private const string AdultCategoryType = "A";

    private const int Created = 201;

    /// <summary>
    /// Sends <c>POST /patron_categories</c> exactly one time (EX-010). The bearer handler never repeats a request
    /// other than a GET.
    /// </summary>
    public async Task<PatronTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentNullException.ThrowIfNull(patronType);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, CategoriesPath))
        {
            Content = new StringContent(Body(code, patronType).ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await ReadJsonAsync(response, cancellationToken);
            if (status == Created)
            {
                return IsCategory(answer, code)
                    ? PatronTypeWriteOutcome.Written
                    : Failed(code, KohaFailure.InvalidResponse, status, kohaErrorCode: null);
            }

            return Failed(code, KohaStatusFailureMapper.ToFailure(status), status, ErrorCodeOf(answer));
        }
        catch (KohaAuthenticationException)
        {
            return Failed(code, KohaFailure.AuthenticationFailed, statusCode: null, kohaErrorCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(code, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(code, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
    }

    /// <summary>Exactly the five fields of brief 004, part 3, "What Minioasis sends to Koha", and the deposit (brief 030, rule 1).</summary>
    private static JsonObject Body(string code, NewPatronType patronType) => new()
    {
        ["patron_category_id"] = code,
        ["name"] = patronType.Name,
        ["enrolment_fee"] = patronType.EnrolmentFee,
        ["enrolment_period"] = patronType.MembershipMonths,
        ["category_type"] = AdultCategoryType,
        ["no_issues_charge"] = patronType.Deposit,
    };

    /// <summary>
    /// The body as JSON, or <c>null</c> when it is not JSON. The deadline handler has already buffered it. The bytes
    /// are read without a charset, so that a charset that .NET does not know cannot fail the read.
    /// </summary>
    private static async Task<JsonDocument?> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// A JSON object whose <c>patron_category_id</c> is the code that was sent, compared exactly. A code or a name that
    /// cannot be read as text is read through <see cref="ReadableJson"/>, so it is not the code and throws nothing.
    /// </summary>
    private static bool IsCategory(JsonDocument? answer, string code) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } category
        && ReadableJson.Text(ReadableJson.Properties(category), "patron_category_id") == code;

    private static string? ErrorCodeOf(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } error
            ? ReadableJson.Text(ReadableJson.Properties(error), "error_code")
            : null;

    private PatronTypeWriteOutcome Failed(string code, KohaFailure failure, int? statusCode, string? kohaErrorCode)
    {
        LogFailure(code, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, KohaErrorCodeLogFilter.Filter(kohaErrorCode));
        return KohaFailurePatronTypeWriteOutcomeMapper.ToPatronTypeWriteOutcome(failure);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addCategory for patron type {PatronTypeCode} failed: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogFailure(string patronTypeCode, string errorCode, int? kohaStatus, string? kohaErrorCode);
}
