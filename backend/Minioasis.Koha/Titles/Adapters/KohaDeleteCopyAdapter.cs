using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Generated.Items;
using Minioasis.Koha.Generated.Items.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Deletes an item (<c>deleteItem</c>) and translates Koha's answer (brief 014, rules 6 and 8; ER-010). The request is sent one time and is never repeated (EX-010).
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
        catch (KohaServiceException exception) when (exception.StatusCode == 409)
        {
            return Refusal(exception, copyId);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, $"deleteItem in titles.delete_copy for copy {copyId}", exception.StatusCode);
        }
    }

    /// <summary>Rule 6: the reason of Koha's 409. A reason that rule 6 does not name is logged.</summary>
    private DeleteCopyOutcome Refusal(KohaServiceException exception, ItemId copyId)
    {
        var outcome = (exception as KohaServiceException<Error>)?.Result?.Error_code switch
        {
            "checked_out" => DeleteCopyOutcome.OnLoan,
            "found_hold" or "last_item_for_hold" or "item_has_holds" => DeleteCopyOutcome.Reserved,
            _ => DeleteCopyOutcome.Refused,
        };
        if (outcome == DeleteCopyOutcome.Refused)
        {
            LogRefused(copyId.Value);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha deleteItem refused in titles.delete_copy for copy {CopyId} for a reason that rule 6 does not name, Koha status 409.")]
    private partial void LogRefused(int copyId);
}
