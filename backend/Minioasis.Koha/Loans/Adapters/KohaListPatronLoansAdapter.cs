using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// Reads a patron's current loans from Koha with one <c>getPatronCheckouts</c> request, and translates Koha's answer
/// into an outcome (brief 007, part 3, rules 9 and 10; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated method cannot send
/// <c>x-koha-embed</c>, and the generated <c>Checkout</c> type converts Koha's date-times to the server's time zone,
/// against rule 7. The path, the parameter, and the header come from <c>getPatronCheckouts</c> in
/// <c>contracts/checkouts.openapi.json</c> (EX-001). <c>_per_page=-1</c> turns off Koha's paging, so that every
/// current loan is returned (Koha 26.11, <c>Koha/REST/Plugin/Objects.pm</c>).
/// </remarks>
internal sealed partial class KohaListPatronLoansAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronLoansAdapter> logger) : IListPatronLoansGateway
{
    public async Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}/checkouts?_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "item.biblio");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            if (status == 200)
            {
                return ReadLoans(answer) is { } loans
                    ? ListPatronLoansGatewayResult.Listed(loans)
                    : Failed(KohaFailure.InvalidResponse, status);
            }

            if (status == 404 && KohaLoanJson.IsNotFound(answer))
            {
                return ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound);
            }

            return Failed(KohaStatusFailureMapper.ToFailure(status), status);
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
    /// A JSON array of checkouts, each an object with a readable embedded <c>item</c> and with a <c>checkout_date</c>
    /// and a <c>due_date</c> in Koha's format. Anything else is an invalid response (<c>null</c>): no loan is left out.
    /// </summary>
    private static List<CurrentLoan>? ReadLoans(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } checkouts)
        {
            return null;
        }

        var loans = new List<CurrentLoan>();
        foreach (var checkout in checkouts.EnumerateArray())
        {
            if (checkout.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(checkout);
            if (!properties.TryGetValue("item", out var embedded)
                || KohaLoanJson.ReadItem(embedded) is not { } item
                || KohaLoanJson.DateTime(properties, "checkout_date") is not { } checkedOutAt
                || KohaLoanJson.DateTime(properties, "due_date") is not { } dueAt)
            {
                return null;
            }

            loans.Add(new CurrentLoan(item.ItemId, item.BibliographicRecordId, item.Barcode, item.Title, checkedOutAt, dueAt));
        }

        return loans;
    }

    private ListPatronLoansGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListPatronLoansGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => ListPatronLoansOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => ListPatronLoansOutcome.Unavailable,
            _ => ListPatronLoansOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getPatronCheckouts failed in loans.list: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
