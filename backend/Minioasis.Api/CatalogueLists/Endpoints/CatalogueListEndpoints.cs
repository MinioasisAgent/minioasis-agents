using Minioasis.Api.CatalogueLists.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.UseCases;

namespace Minioasis.Api.CatalogueLists.Endpoints;

/// <summary>
/// The six routes of brief 026, part 3: search, add, and remove, once for the publisher list and once for the source
/// list. The two lists behave the same, so each pair of routes shares one handler, which passes on the list that its
/// path names. The use cases' responses have the shapes of the contract's schemas.
/// </summary>
internal static class CatalogueListEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueListEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapList(endpoints, "/api/v1/publishers", CatalogueList.Publishers);
        MapList(endpoints, "/api/v1/sources", CatalogueList.Sources);
        return endpoints;
    }

    private static void MapList(IEndpointRouteBuilder endpoints, string path, CatalogueList list)
    {
        endpoints.MapPost(
            path + "/search",
            (ISearchCatalogueListUseCase useCase, ApplicationResultHttpMapper mapper, HttpContext context, CancellationToken cancellationToken) =>
                SearchAsync(list, useCase, mapper, context, cancellationToken));
        endpoints.MapPost(
            path,
            (IAddCatalogueEntryUseCase useCase, ApplicationResultHttpMapper mapper, HttpContext context, CancellationToken cancellationToken) =>
                AddAsync(list, useCase, mapper, context, cancellationToken));
        endpoints.MapDelete(
            path + "/{id}",
            (string id, IDeleteCatalogueEntryUseCase useCase, ApplicationResultHttpMapper mapper, HttpContext context, CancellationToken cancellationToken) =>
                DeleteAsync(list, id, useCase, mapper, context, cancellationToken));
    }

    private static async Task<IResult> SearchAsync(
        CatalogueList list,
        ISearchCatalogueListUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonCatalogueListRequestMapper.ReadSearchAsync(list, context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> AddAsync(
        CatalogueList list,
        IAddCatalogueEntryUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonCatalogueListRequestMapper.ReadAddAsync(list, context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            entry => entry,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> DeleteAsync(
        CatalogueList list,
        string id,
        IDeleteCatalogueEntryUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteCatalogueEntryRequest(list, id), cancellationToken), context);
}
