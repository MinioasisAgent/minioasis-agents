using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// Removes an entry from a catalogue list (<c>deletePublisher</c> and <c>deleteSource</c>, brief 026, part 3): checks
/// the number, reads the entry, and deletes it only when it belongs to the list that the route names (rule 4). The
/// delete is sent one time and never again (rule 7). No title and no copy changes (rule 6). A title or a copy that
/// holds the entry's number then shows it as a value that is not in the list (brief 032, rule 5); brief 033 refuses
/// to remove an entry in use.
/// </summary>
internal sealed class DeleteCatalogueEntryUseCase(IDeleteCatalogueEntryGateway gateway) : IDeleteCatalogueEntryUseCase
{
    public async Task<ApplicationResult<CatalogueEntryDeletedResponse>> ExecuteAsync(
        DeleteCatalogueEntryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!CatalogueEntryId.TryCreate(request.Id, out var entryId))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidIdentifier);
        }

        var read = await gateway.ReadCatalogueEntryAsync(entryId, cancellationToken);
        switch (read.Outcome)
        {
            case ReadCatalogueEntryOutcome.Found when read.List == request.List:
                break;
            case ReadCatalogueEntryOutcome.Found or ReadCatalogueEntryOutcome.NotFound:
                return Failure(request.List, CatalogueListErrorDefinitions.NotFound);
            case ReadCatalogueEntryOutcome.AuthenticationFailed:
                return Failure(request.List, KohaErrorDefinitions.AuthenticationFailed);
            case ReadCatalogueEntryOutcome.InvalidResponse:
                return Failure(request.List, KohaErrorDefinitions.InvalidResponse);
            case ReadCatalogueEntryOutcome.Unavailable:
                return Failure(request.List, KohaErrorDefinitions.Unavailable);
            default:
                throw new InvalidOperationException($"The gateway returned the unknown outcome {read.Outcome}.");
        }

        var deleted = await gateway.DeleteCatalogueEntryAsync(entryId, cancellationToken);
        return deleted switch
        {
            DeleteCatalogueEntryOutcome.Deleted => ApplicationResult<CatalogueEntryDeletedResponse>.Success(
                new CatalogueEntryDeletedResponse(entryId.ToString())),
            DeleteCatalogueEntryOutcome.NotFound => Failure(request.List, CatalogueListErrorDefinitions.NotFound),
            DeleteCatalogueEntryOutcome.AuthenticationFailed => Failure(request.List, KohaErrorDefinitions.AuthenticationFailed),
            DeleteCatalogueEntryOutcome.InvalidResponse => Failure(request.List, KohaErrorDefinitions.InvalidResponse),
            DeleteCatalogueEntryOutcome.Unavailable => Failure(request.List, KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {deleted}."),
        };
    }

    private static ApplicationResult<CatalogueEntryDeletedResponse> Failure(
        CatalogueList list,
        ApplicationErrorDefinition definition) =>
        ApplicationResult<CatalogueEntryDeletedResponse>.Failure(
            new ApplicationError(definition, CatalogueListOperationNames.Delete(list), new Dictionary<string, string>()));
}
