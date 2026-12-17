using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// Adds an entry to a catalogue list (<c>addPublisher</c> and <c>addSource</c>, brief 026, part 3): checks the name,
/// reads the entries of the list that have the same name, and creates the entry only when none of them has it (rules 2
/// and 3). The entry is sent one time and never again (rule 7).
/// </summary>
public sealed class AddCatalogueEntryUseCase(
    IFindCatalogueEntryGateway finder,
    IAddCatalogueEntryGateway creator) : IUseCase<AddCatalogueEntryRequest, CatalogueEntryResponse>
{
    public async Task<ApplicationResult<CatalogueEntryResponse>> ExecuteAsync(
        AddCatalogueEntryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Name is null)
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidRequest);
        }

        if (!CatalogueEntryName.TryCreate(request.Name, out var name))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidName);
        }

        var sameName = await finder.FindCatalogueEntriesAsync(request.List, name, cancellationToken);
        if (CatalogueListRules.Named(sameName, name) is not null)
        {
            return Failure(
                request.List,
                CatalogueListErrorDefinitions.NameInUse,
                new Dictionary<string, string> { ["name"] = name });
        }

        var entryId = await creator.AddCatalogueEntryAsync(request.List, name, cancellationToken);
        return ApplicationResult<CatalogueEntryResponse>.Success(
            new CatalogueEntryResponse(entryId.ToString(CultureInfo.InvariantCulture), name));
    }

    private static ApplicationResult<CatalogueEntryResponse> Failure(
        CatalogueList list,
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string>? metadata = null) =>
        ApplicationResult<CatalogueEntryResponse>.Failure(new ApplicationError(
            definition,
            CatalogueListOperationNames.Add(list),
            metadata ?? new Dictionary<string, string>()));
}
