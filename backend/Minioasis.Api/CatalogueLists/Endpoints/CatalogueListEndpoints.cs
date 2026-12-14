using Minioasis.Api.CatalogueLists.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.UseCases;

namespace Minioasis.Api.CatalogueLists.Endpoints;

/// <summary>
/// The routes of brief 026, part 3, brief 032, part 3, and brief 033, part 3: search, add, rename, and remove for the
/// publisher, source, series, and tag lists. The lists behave the same, so the routes of one kind share one handler,
/// which passes on the list that its path names. The use cases' responses have the shapes of the contract's schemas.
/// </summary>
internal static class CatalogueListEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueListEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapList(endpoints, "/api/v1/publishers", CatalogueList.Publishers);
        MapList(endpoints, "/api/v1/sources", CatalogueList.Sources);
        MapList(endpoints, "/api/v1/series", CatalogueList.Series);
        MapList(endpoints, "/api/v1/tags", CatalogueList.Tags);
        return endpoints;
    }

    /// <summary>The search, add, rename, and remove routes of a list.</summary>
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
        endpoints.MapPut(
            path + "/{id}",
            (string id, IRenameCatalogueEntryUseCase useCase, ApplicationResultHttpMapper mapper, HttpContext context, CancellationToken cancellationToken) =>
                RenameAsync(list, id, useCase, mapper, context, cancellationToken));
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

    private static async Task<IResult> RenameAsync(
        CatalogueList list,
        string id,
        IRenameCatalogueEntryUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonCatalogueListRequestMapper.ReadRenameAsync(list, id, context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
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
