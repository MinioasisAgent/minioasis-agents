using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// Removes an entry from a catalogue list (<c>deletePublisher</c>, <c>deleteSource</c>, <c>deleteSeries</c>, and
/// <c>deleteTag</c>; brief 026, part 3; brief 033, part 3): checks the number, reads the entry, which must belong to the
/// list that the route names (brief 026, rule 4), checks that no title and no copy uses it (brief 033, rule 3), and
/// only then deletes it. The delete is sent one time and never again (brief 033, rule 4).
/// </summary>
public sealed class DeleteCatalogueEntryUseCase(
    IReadCatalogueEntryGateway reader,
    IFindCatalogueEntryUseGateway useFinder,
    IDeleteCatalogueEntryGateway deleter) : IUseCase<DeleteCatalogueEntryRequest, CatalogueEntryDeletedResponse>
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

        var read = await reader.ReadCatalogueEntryAsync(entryId, cancellationToken);
        if (!CatalogueListRules.IsIn(read, request.List))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.NotFound);
        }

        if (await useFinder.FindCatalogueEntryUseAsync(request.List, entryId, cancellationToken))
        {
            return Failure(
                request.List,
                CatalogueListErrorDefinitions.InUse,
                new Dictionary<string, string> { ["name"] = read.Name });
        }

        return await deleter.DeleteCatalogueEntryAsync(entryId, cancellationToken)
            ? ApplicationResult<CatalogueEntryDeletedResponse>.Success(new CatalogueEntryDeletedResponse(entryId.ToString()))
            : Failure(request.List, CatalogueListErrorDefinitions.NotFound);
    }

    private static ApplicationResult<CatalogueEntryDeletedResponse> Failure(
        CatalogueList list,
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string>? metadata = null) =>
        ApplicationResult<CatalogueEntryDeletedResponse>.Failure(new ApplicationError(
            definition,
            CatalogueListOperationNames.Delete(list),
            metadata ?? new Dictionary<string, string>()));
}
