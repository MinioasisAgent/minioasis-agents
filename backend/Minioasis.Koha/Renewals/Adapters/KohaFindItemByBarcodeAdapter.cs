using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Renewals.Adapters;

/// <summary>
/// Finds the item to renew by its exact barcode with one <c>listItems</c> request, as checking out a book does, and
/// translates Koha's answer into an outcome (brief 021, rule 3; ER-010). No log line holds the barcode.
/// </summary>
internal sealed partial class KohaFindItemByBarcodeAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaFindItemByBarcodeAdapter> logger) : IFindItemByBarcodeGateway
{
    public async Task<FindItemByBarcodeGatewayResult> FindItemByBarcodeAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(barcode);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        try
        {
            var lookup = await KohaItemByBarcode.FindAsync(client, options.Value.ApiBaseAddress, barcode, cancellationToken);
            if (lookup.Failure is { } failure)
            {
                return Failed(failure, lookup.Status);
            }

            return lookup.Item is { } item
                ? FindItemByBarcodeGatewayResult.Found(item.ItemId)
                : FindItemByBarcodeGatewayResult.Failed(FindItemByBarcodeOutcome.NotFound);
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

    private FindItemByBarcodeGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return FindItemByBarcodeGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => FindItemByBarcodeOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => FindItemByBarcodeOutcome.Unavailable,
            _ => FindItemByBarcodeOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listItems failed in renewals.renew_by_barcode: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
