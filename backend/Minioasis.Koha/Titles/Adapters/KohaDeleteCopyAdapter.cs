using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Items;
using Minioasis.Koha.Generated.Items.Contracts;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Deletes an item (<c>deleteItem</c>) and translates Koha's answer into an outcome (brief 014, rules 6 and 8;
/// ER-010). The request is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// Koha refuses to delete an item through <c>Koha::Item-&gt;safe_to_delete</c> and answers 409 with its reason in
/// <c>error_code</c>. Koha's contract names the reasons <c>book_on_loan</c> and <c>book_reserved</c>, but Koha sends
/// <c>checked_out</c>, <c>found_hold</c>, <c>last_item_for_hold</c>, and <c>item_has_holds</c> (brief 014, part 4).
/// </remarks>
internal sealed partial class KohaDeleteCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaDeleteCopyAdapter> logger) : IDeleteCopyGateway
{
    public async Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(copyId);

        var client = new GeneratedKohaItemClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            await client.DeleteItemAsync(copyId.Value, cancellationToken);
            return DeleteCopyOutcome.Deleted;
        }
        catch (KohaServiceException exception)
        {
            return Failed(Translate(exception), copyId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(DeleteCopyOutcome.AuthenticationFailed, copyId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(DeleteCopyOutcome.Unavailable, copyId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(DeleteCopyOutcome.Unavailable, copyId, statusCode: null);
        }
    }

    /// <summary>Rule 6 for a 409, and the translation of brief 013, rule 10, for every other answer.</summary>
    private static DeleteCopyOutcome Translate(KohaServiceException exception) => exception.StatusCode switch
    {
        409 => (exception as KohaServiceException<Error>)?.Result?.Error_code switch
        {
            "checked_out" => DeleteCopyOutcome.OnLoan,
            "found_hold" or "last_item_for_hold" or "item_has_holds" => DeleteCopyOutcome.Reserved,
            _ => DeleteCopyOutcome.Refused,
        },
        401 or 403 => DeleteCopyOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => DeleteCopyOutcome.Unavailable,
        _ => DeleteCopyOutcome.InvalidResponse,
    };

    private DeleteCopyOutcome Failed(DeleteCopyOutcome outcome, ItemId copyId, int? statusCode)
    {
        if (outcome is not (DeleteCopyOutcome.OnLoan or DeleteCopyOutcome.Reserved))
        {
            LogFailure(copyId.Value, outcome, statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha deleteItem failed in titles.delete_copy for copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int copyId, DeleteCopyOutcome outcome, int? kohaStatus);
}
