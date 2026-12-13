using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Biblios;
using Minioasis.Koha.Generated.Biblios.Contracts;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Creates a copy of a title in Koha (<c>addBiblioItem</c>) and translates Koha's answer into an outcome (brief 013,
/// rule 10; ER-010). The request is sent one time and is never repeated (rule 9; EX-010).
/// </summary>
/// <remarks>
/// The copy is sent without an item type, so that Koha gives it the title's material type, and with the library
/// <c>MINIOASIS_KOHA_LIBRARY_ID</c> as its home and holding library (brief 013, part 4). Its source, the number of an
/// entry of the source list (brief 032, part 3), is the item's <c>acquisition_source</c>, which is left out when the
/// copy has none (brief 026, decision 3). Its price is the item's
/// <c>replacement_price</c>, which is left out when the copy has none (brief 031, decision 1). The generated client
/// sends the price as a double, which holds every price of rule 1 closely enough that its shortest form is the price.
/// </remarks>
internal sealed partial class KohaAddCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddCopyAdapter> logger) : IAddCopyGateway
{
    public async Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copy);

        var client = new GeneratedKohaBiblioClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };
        var item = new Item
        {
            External_id = copy.Barcode,
            Callnumber = copy.ShelfMark,
            Acquisition_source = copy.SourceId,
            Replacement_price = (double?)copy.Price,
            Home_library_id = options.Value.LibraryId,
            Holding_library_id = options.Value.LibraryId,
        };

        try
        {
            var created = await client.AddBiblioItemAsync(titleId.Value, item, cancellationToken);
            return created.Item_id > 0
                ? AddCopyGatewayResult.Added(new StoredCopy(
                    created.Item_id,
                    created.External_id,
                    created.Callnumber,
                    KohaCopySource.Read(created.Acquisition_source),
                    created.Replacement_price is > 0 and var price ? (decimal)price : null))
                : Failed(AddCopyOutcome.InvalidResponse, titleId, statusCode: 201);
        }
        catch (KohaServiceException exception)
        {
            return Failed(Translate(exception.StatusCode), titleId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(AddCopyOutcome.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(AddCopyOutcome.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(AddCopyOutcome.Unavailable, titleId, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 013, rule 10, for an answer of Koha that is not a usable 201. A 201 whose body cannot
    /// be read is an invalid response.
    /// </summary>
    private static AddCopyOutcome Translate(int status) => status switch
    {
        409 => AddCopyOutcome.BarcodeInUse,
        404 => AddCopyOutcome.TitleNotFound,
        401 or 403 => AddCopyOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => AddCopyOutcome.Unavailable,
        _ => AddCopyOutcome.InvalidResponse,
    };

    private AddCopyGatewayResult Failed(AddCopyOutcome outcome, TitleId titleId, int? statusCode)
    {
        if (outcome is not (AddCopyOutcome.BarcodeInUse or AddCopyOutcome.TitleNotFound))
        {
            LogFailure(titleId.Value, outcome, statusCode);
        }

        return AddCopyGatewayResult.Failed(outcome);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addBiblioItem failed in titles.add_copy for title {TitleId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int titleId, AddCopyOutcome outcome, int? kohaStatus);
}
