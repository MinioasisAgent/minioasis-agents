using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Stores and deletes the patron attributes <c>DEFERRED</c> and <c>TERMINATED</c> of brief 030 (rules 5 and 6), and
/// translates Koha's answers into outcomes (ER-010). Each write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here, as in <c>KohaMembershipAdapter</c>, so that each body holds exactly the type and the
/// value. The paths, methods, and bodies come from <c>addPatronAttribute</c> and <c>deletePatronAttribute</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001). Koha answers 201 to a stored attribute and 204 to a deleted one,
/// and 404 <c>not_found</c> to an attribute that is already gone (test Koha, 26.11). No log line holds a value.
/// </remarks>
internal sealed partial class KohaPatronMarkAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPatronMarkAdapter> logger) : IPatronMarkGateway
{
    public Task<PatronMarkOutcome> AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(chargeId);
        return AddAsync(patronId, KohaPatronAttributeTypes.Deferred, chargeId.ToString(), cancellationToken);
    }

    public Task<PatronMarkOutcome> AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        return AddAsync(patronId, KohaPatronAttributeTypes.Terminated, KohaTerminatedValue.Format(on, reason), cancellationToken);
    }

    public async Task<PatronMarkOutcome> RemoveDeferralAsync(
        PatronId patronId,
        PatronDeferral deferral,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(deferral);

        var (status, answer, failure) = await SendAsync(
            HttpMethod.Delete,
            $"patrons/{patronId}/extended_attributes/{deferral.AttributeId.ToString(CultureInfo.InvariantCulture)}",
            body: null,
            cancellationToken);
        using (answer)
        {
            return status == 204 || (status == 404 && IsNotFound(answer))
                ? PatronMarkOutcome.Done
                : Failed("deletePatronAttribute", patronId, failure, status);
        }
    }

    private async Task<PatronMarkOutcome> AddAsync(PatronId patronId, string type, string value, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["type"] = type, ["value"] = value };
        var (status, answer, failure) = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/extended_attributes", body, cancellationToken);
        answer?.Dispose();
        return status == 201 ? PatronMarkOutcome.Done : Failed("addPatronAttribute", patronId, failure, status);
    }

    /// <summary>
    /// Sends one request and reads the answer as JSON. A failure to get a token, a lost connection, and the deadline
    /// become a failure without a status; a cancellation by the caller travels up (ER-009).
    /// </summary>
    private async Task<(int? Status, JsonDocument? Answer, KohaFailure? Failure)> SendAsync(
        HttpMethod method,
        string path,
        JsonObject? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            return ((int)response.StatusCode, await KohaJsonBody.ReadAsync(response, cancellationToken), null);
        }
        catch (KohaAuthenticationException)
        {
            return (null, null, KohaFailure.AuthenticationFailed);
        }
        catch (HttpRequestException)
        {
            return (null, null, KohaFailure.Unavailable);
        }
        catch (TimeoutException)
        {
            return (null, null, KohaFailure.Unavailable);
        }
    }

    private static bool IsNotFound(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") == "not_found";

    private PatronMarkOutcome Failed(string operation, PatronId patronId, KohaFailure? failure, int? status)
    {
        var kohaFailure = failure ?? KohaStatusFailureMapper.ToFailure(status!.Value);
        LogFailure(operation, patronId.Value, KohaFailureErrorDefinitionMapper.ToErrorDefinition(kohaFailure).Code, status);
        return kohaFailure switch
        {
            KohaFailure.AuthenticationFailed => PatronMarkOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => PatronMarkOutcome.Unavailable,
            _ => PatronMarkOutcome.InvalidResponse,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {KohaOperation} failed for a mark of patron {PatronId}: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, int patronId, string errorCode, int? kohaStatus);
}
