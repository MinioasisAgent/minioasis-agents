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
/// Gives an entry of a catalogue list a new name (<c>renamePublisher</c>, <c>renameSource</c>, <c>renameSeries</c>,
/// and <c>renameTag</c>; brief 033, part 3): checks the number and the name (rule 1), reads the entry, which must
/// belong to the list that the route names, reads the entries of the list that have the new name, and writes the name
/// only when no other entry has it (rule 2). The name is sent one time and never again (rule 4). Titles and copies hold
/// the entry's number, so they show the new name at once (decision 1).
/// </summary>
public sealed class RenameCatalogueEntryUseCase(
    IReadCatalogueEntryGateway reader,
    IFindCatalogueEntryGateway finder,
    IRenameCatalogueEntryGateway renamer) : IUseCase<RenameCatalogueEntryRequest, CatalogueEntryResponse>
{
    public async Task<ApplicationResult<CatalogueEntryResponse>> ExecuteAsync(
        RenameCatalogueEntryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!CatalogueEntryId.TryCreate(request.Id, out var entryId))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidIdentifier);
        }

        if (request.Name is null)
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidRequest);
        }

        if (!CatalogueEntryName.TryCreate(request.Name, out var name))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidName);
        }

        var read = await reader.ReadCatalogueEntryAsync(entryId, cancellationToken);
        if (!CatalogueListRules.IsIn(read, request.List))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.NotFound);
        }

        var sameName = await finder.FindCatalogueEntriesAsync(request.List, name, cancellationToken);
        if (CatalogueListRules.Named(sameName.Where(entry => entry.Id != entryId.Value), name) is not null)
        {
            return Failure(
                request.List,
                CatalogueListErrorDefinitions.NameInUse,
                new Dictionary<string, string> { ["name"] = name });
        }

        return await renamer.RenameCatalogueEntryAsync(entryId, name, cancellationToken)
            ? ApplicationResult<CatalogueEntryResponse>.Success(new CatalogueEntryResponse(entryId.ToString(), name))
            : Failure(request.List, CatalogueListErrorDefinitions.NotFound);
    }

    private static ApplicationResult<CatalogueEntryResponse> Failure(
        CatalogueList list,
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string>? metadata = null) =>
        ApplicationResult<CatalogueEntryResponse>.Failure(new ApplicationError(
            definition,
            CatalogueListOperationNames.Rename(list),
            metadata ?? new Dictionary<string, string>()));
}
