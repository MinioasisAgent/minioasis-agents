using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Renewals.Adapters;

/// <summary>
/// Renews a loan in Koha with one <c>renewCheckout</c> request, and translates Koha's answer into an outcome (brief 021,
/// rules 5 to 8; ER-010). The write is sent one time and is never repeated, not even after a 401 (rule 11; EX-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated <c>RenewCheckoutAsync</c> always
/// sends a JSON body, and rule 7 sends none. The path and the method come from <c>renewCheckout</c> in
/// <c>contracts/checkouts.openapi.json</c> (EX-001). The request has no body, no <c>seen</c> parameter, and no
/// <c>x-koha-override</c> header, so Koha calculates the new due date from its circulation rules (rule 7). No log line
/// holds Koha's answer.
/// </remarks>
internal sealed partial class KohaRenewLoanAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaRenewLoanAdapter> logger) : IRenewLoanGateway
{
    /// <summary>The table of rule 6: Koha's <c>error_code</c> of a 403 and its outcome. Any other code is <see cref="RenewLoanOutcome.Refused"/>.</summary>
    private static readonly IReadOnlyDictionary<string, RenewLoanOutcome> RefusalTable = new Dictionary<string, RenewLoanOutcome>(StringComparer.Ordinal)
    {
        ["too_many"] = RenewLoanOutcome.LimitReached,
        ["too_unseen"] = RenewLoanOutcome.LimitReached,
        ["on_reserve"] = RenewLoanOutcome.Reserved,
        ["recalled"] = RenewLoanOutcome.Reserved,
        ["booked"] = RenewLoanOutcome.Reserved,
        ["overdue"] = RenewLoanOutcome.Overdue,
        ["restriction"] = RenewLoanOutcome.PatronBlocked,
        ["too_much_owing"] = RenewLoanOutcome.PatronOwes,
        ["too_soon"] = RenewLoanOutcome.TooSoon,
    };

    public async Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loanId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, $"checkouts/{loanId}/renewal"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            switch (status)
            {
                case 201:
                    return ReadRenewal(answer) is { } renewed
                        ? RenewLoanGatewayResult.Renewed(renewed)
                        : RenewedWithoutUsableAnswer(loanId);
                case 404 when KohaLoanJson.IsNotFound(answer):
                    return RenewLoanGatewayResult.Failed(RenewLoanOutcome.NotOnLoan);
                case 403 when ErrorCode(answer) is { } code:
                    return RefusalTable.TryGetValue(code, out var outcome)
                        ? RenewLoanGatewayResult.Failed(outcome)
                        : RenewLoanGatewayResult.Refused(code);
                default:
                    return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }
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
    /// The <c>error_code</c> of Koha's refusal, or <c>null</c> when the answer has none, as Koha's own refusal of the
    /// service account has none (rule 6).
    /// </summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") is { Length: > 0 } code
            ? code
            : null;

    /// <summary>The new due date-time and the renewal count of Koha's 201 (rule 8), or <c>null</c> when either cannot be used.</summary>
    private static RenewedLoan? ReadRenewal(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } checkout)
        {
            return null;
        }

        var properties = ReadableJson.Properties(checkout);
        return KohaLoanJson.DateTime(properties, "due_date") is { } dueAt && KohaLoanJson.RenewalsCount(properties) is { } renewals
            ? new RenewedLoan(dueAt, renewals)
            : null;
    }

    private RenewLoanGatewayResult RenewedWithoutUsableAnswer(LoanId loanId)
    {
        LogRenewedWithoutUsableAnswer(loanId.Value);
        return Failed(KohaFailure.InvalidResponse, statusCode: 201);
    }

    private RenewLoanGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return RenewLoanGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => RenewLoanOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => RenewLoanOutcome.Unavailable,
            _ => RenewLoanOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha renewCheckout failed in a renewal: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha renewCheckout answered 201 for checkout {CheckoutId}, but the answer holds no usable due date and " +
            "renewal count. The loan is renewed.")]
    private partial void LogRenewedWithoutUsableAnswer(int checkoutId);
}
