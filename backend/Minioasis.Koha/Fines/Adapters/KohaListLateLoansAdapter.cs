using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Fines.Adapters;

/// <summary>
/// Reads the current loans of several patrons that were due before a moment, with one <c>listCheckouts</c> request, and
/// translates Koha's answer into an outcome (brief 036, part 3; ER-010).
/// </summary>
/// <remarks>
/// The path, the parameters, and the header come from <c>listCheckouts</c> in <c>contracts/checkouts.openapi.json</c>
/// (EX-001). The request is built here, because the generated method cannot send <c>x-koha-embed</c>. Koha passes
/// <c>q</c> to its search and allows <c>-in</c> and <c>&lt;</c> (Koha <c>v26.11.00</c>, <c>Koha/REST/V1/Checkouts.pm</c>
/// and <c>Koha/REST/Plugin/Query.pm</c>); the due date-time is compared as an RFC 3339 date-time, because a plain date
/// answers 400 (test Koha, 26.11, 2026-12-15). <c>_per_page=-1</c> turns off Koha's paging, which otherwise answers 20
/// loans. The embedded item carries the copy's price (brief 031, rule 6). No patron number is logged.
/// </remarks>
internal sealed partial class KohaListLateLoansAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListLateLoansAdapter> logger) : IListLateLoansGateway
{
    /// <summary>Writes <c>&lt;</c> and <c>+</c> as themselves, not as <c>\u003C</c> and <c>\u002B</c>; the URL escapes them.</summary>
    private static readonly JsonSerializerOptions QueryWriting = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public async Task<FinesGatewayResult<IReadOnlyList<PatronLateLoan>>> ListLateLoansAsync(
        IReadOnlyCollection<PatronId> patronIds,
        DateTimeOffset dueBefore,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronIds);
        ArgumentOutOfRangeException.ThrowIfZero(patronIds.Count);

        var query = new JsonObject
        {
            ["patron_id"] = new JsonObject { ["-in"] = new JsonArray([.. patronIds.Select(id => JsonValue.Create(id.Value))]) },
            ["due_date"] = new JsonObject
            {
                ["<"] = dueBefore.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)
            },
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"checkouts?q={Uri.EscapeDataString(query.ToJsonString(QueryWriting))}&_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "item");

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadLoans(answer) is { } loans
                ? FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Read(loans)
                : Failed(KohaFailure.InvalidResponse, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// A JSON array of checkouts, each an object with a positive <c>patron_id</c>, a <c>due_date</c> in Koha's format, and
    /// an embedded item that <see cref="KohaLoanJson.ReadItem"/> reads. Anything else is an invalid response
    /// (<c>null</c>): no loan is left out.
    /// </summary>
    private static List<PatronLateLoan>? ReadLoans(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } checkouts)
        {
            return null;
        }

        var loans = new List<PatronLateLoan>();
        foreach (var checkout in checkouts.EnumerateArray())
        {
            if (checkout.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(checkout);
            if (!properties.TryGetValue("patron_id", out var patron)
                || patron.ValueKind != JsonValueKind.Number
                || !patron.TryGetInt32(out var number)
                || !PatronId.TryCreate(number, out var patronId)
                || KohaLoanJson.DateTime(properties, "due_date") is not { } dueAt
                || !properties.TryGetValue("item", out var embedded)
                || KohaLoanJson.ReadItem(embedded) is not { } item)
            {
                return null;
            }

            loans.Add(new PatronLateLoan(patronId, new LateLoan(dueAt, item.Price)));
        }

        return loans;
    }

    private FinesGatewayResult<IReadOnlyList<PatronLateLoan>> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => FinesGatewayOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => FinesGatewayOutcome.Unavailable,
            _ => FinesGatewayOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCheckouts failed in patrons.search: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
