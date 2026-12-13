using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Titles.Requests;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.UseCases;

namespace Minioasis.Api.Titles.Endpoints;

/// <summary>
/// The route of brief 010, part 3, the five routes that remain of brief 013, part 3, the four of brief 014, part 3, and the
/// two of brief 031, part 3. The use cases' responses have the shapes of the contract's schemas.
/// </summary>
internal static class TitleEndpoints
{
    public static IEndpointRouteBuilder MapTitleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/material-types", ListMaterialTypesAsync);
        endpoints.MapGet("/api/v1/languages", ListLanguagesAsync);
        endpoints.MapPost("/api/v1/titles", AddTitleAsync);
        endpoints.MapPost("/api/v1/titles/search", SearchTitlesAsync);
        endpoints.MapGet("/api/v1/titles/{id}", GetTitleAsync);
        endpoints.MapPost("/api/v1/titles/{id}/copies", AddCopyAsync);
        endpoints.MapPut("/api/v1/titles/{id}", UpdateTitleAsync);
        endpoints.MapDelete("/api/v1/titles/{id}", DeleteTitleAsync);
        endpoints.MapPut("/api/v1/titles/{id}/copies/{copyId}", UpdateCopyAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}", DeleteCopyAsync);
        endpoints.MapPost("/api/v1/titles/{id}/copies/{copyId}/lost", MarkCopyLostAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}/lost", MarkCopyFoundAsync);
        return endpoints;
    }

    private static async Task<IResult> ListMaterialTypesAsync(
        IListMaterialTypesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(cancellationToken), context);

    private static async Task<IResult> ListLanguagesAsync(
        IListLanguagesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(cancellationToken), context);

    private static async Task<IResult> AddTitleAsync(
        IAddTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonTitleRequestMapper.ReadAddTitleAsync(context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            created => created,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> SearchTitlesAsync(
        ISearchTitlesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonSearchTitlesRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static async Task<IResult> GetTitleAsync(
        string id,
        IGetTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new GetTitleRequest(id), cancellationToken), context);

    private static async Task<IResult> AddCopyAsync(
        string id,
        IAddCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonTitleRequestMapper.ReadAddCopyAsync(id, context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            copy => copy,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> UpdateTitleAsync(
        string id,
        IUpdateTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var fields = await JsonTitleRequestMapper.ReadAddTitleAsync(context.Request, cancellationToken);
        return mapper.MapNoContent(await useCase.ExecuteAsync(new UpdateTitleRequest(id, fields), cancellationToken), context);
    }

    private static async Task<IResult> DeleteTitleAsync(
        string id,
        IDeleteTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteTitleRequest(id), cancellationToken), context);

    private static async Task<IResult> UpdateCopyAsync(
        string id,
        string copyId,
        IUpdateCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var fields = await JsonTitleRequestMapper.ReadAddCopyAsync(id, context.Request, cancellationToken);
        return mapper.MapNoContent(await useCase.ExecuteAsync(new UpdateCopyRequest(copyId, fields), cancellationToken), context);
    }

    private static async Task<IResult> DeleteCopyAsync(
        string id,
        string copyId,
        IDeleteCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteCopyRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> MarkCopyLostAsync(
        string id,
        string copyId,
        IMarkCopyLostUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkCopyLostRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> MarkCopyFoundAsync(
        string id,
        string copyId,
        IMarkCopyFoundUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkCopyFoundRequest(id, copyId), cancellationToken), context);
}
