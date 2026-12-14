using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// Lists one page of a catalogue list, all of its entries or those whose name contains every word of the text
/// (<c>searchPublishers</c> and <c>searchSources</c>, brief 026, part 3, rule 1). When the read fails, nothing is
/// returned in part.
/// </summary>
public sealed class SearchCatalogueListUseCase(ISearchCatalogueListGateway gateway) : IUseCase<SearchCatalogueListRequest, CatalogueListPageResponse>
{
    public async Task<ApplicationResult<CatalogueListPageResponse>> ExecuteAsync(
        SearchCatalogueListRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Text is null)
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidRequest);
        }

        if (!CatalogueSearch.TryCreate(request.Text, out var search))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidSearch);
        }

        if (!ListPage.TryCreate(request.Page, request.PageSize, out var page))
        {
            return Failure(request.List, CatalogueListErrorDefinitions.InvalidPage);
        }

        var found = await gateway.SearchCatalogueListAsync(request.List, search, page, cancellationToken);
        if (!found.IsListed)
        {
            return Failure(request.List, ListRules.ErrorOf(found.Outcome));
        }

        return ApplicationResult<CatalogueListPageResponse>.Success(new CatalogueListPageResponse(
            found.Total,
            [.. found.Entries.Select(entry => new CatalogueEntryResponse(
                entry.Id.ToString(CultureInfo.InvariantCulture),
                entry.Name))]));
    }

    private static ApplicationResult<CatalogueListPageResponse> Failure(
        CatalogueList list,
        ApplicationErrorDefinition definition) =>
        ApplicationResult<CatalogueListPageResponse>.Failure(
            new ApplicationError(definition, CatalogueListOperationNames.Search(list), new Dictionary<string, string>()));
}
