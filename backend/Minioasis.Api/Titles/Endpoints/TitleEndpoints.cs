using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Titles.Requests;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.UseCases;

namespace Minioasis.Api.Titles.Endpoints;

/// <summary>
/// The two routes of brief 010, part 3, the five routes that remain of brief 013, part 3, the four of brief 014, part 3, and the
/// two of brief 031, part 3, the one of brief 044, part 3, the two of brief 055, part 3, and the one of brief 059, part 3.
/// The use cases' responses have the shapes of the contract's schemas.
/// </summary>
internal static class TitleEndpoints
{
    public static IEndpointRouteBuilder MapTitleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/material-types", ListMaterialTypesAsync);
        endpoints.MapGet("/api/v1/languages", ListLanguagesAsync);
        endpoints.MapPost("/api/v1/titles", AddTitleAsync);
        endpoints.MapPost("/api/v1/titles/search", SearchTitlesAsync);
        endpoints.MapPost("/api/v1/titles/count", CountTitlesAsync);
        endpoints.MapPost("/api/v1/titles/find-by-barcode", FindTitleByBarcodeAsync);
        endpoints.MapGet("/api/v1/titles/{id}", GetTitleAsync);
        endpoints.MapPost("/api/v1/titles/{id}/copies", AddCopyAsync);
        endpoints.MapPut("/api/v1/titles/{id}", UpdateTitleAsync);
        endpoints.MapDelete("/api/v1/titles/{id}", DeleteTitleAsync);
        endpoints.MapPut("/api/v1/titles/{id}/copies/{copyId}", UpdateCopyAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}", DeleteCopyAsync);
        endpoints.MapPost("/api/v1/titles/{id}/copies/{copyId}/lost", MarkCopyLostAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}/lost", MarkCopyFoundAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}/damaged", MarkCopyRepairedAsync);
        endpoints.MapPost("/api/v1/titles/{id}/copies/{copyId}/withdrawn", WithdrawCopyAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/copies/{copyId}/withdrawn", PutBackCopyAsync);
        return endpoints;
    }

    private static async Task<IResult> ListMaterialTypesAsync(
        ListMaterialTypesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(cancellationToken), context);

    private static async Task<IResult> ListLanguagesAsync(
        ListLanguagesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(cancellationToken), context);

    private static async Task<IResult> AddTitleAsync(
        AddTitleRequest request,
        AddTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            created => created,
            StatusCodes.Status201Created);

    private static async Task<IResult> SearchTitlesAsync(
        SearchTitlesRequest request,
        SearchTitlesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);

    private static async Task<IResult> CountTitlesAsync(
        CountTitlesRequest request,
        CountTitlesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);

    private static async Task<IResult> FindTitleByBarcodeAsync(
        FindTitleByBarcodeRequest request,
        FindTitleByBarcodeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);

    private static async Task<IResult> GetTitleAsync(
        string id,
        GetTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new GetTitleRequest(id), cancellationToken), context);

    private static async Task<IResult> AddCopyAsync(
        string id,
        CopyRequestBody body,
        AddCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(CopyRequest(id, body), cancellationToken),
            context,
            copy => copy,
            StatusCodes.Status201Created);

    private static async Task<IResult> UpdateTitleAsync(
        string id,
        AddTitleRequest fields,
        UpdateTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new UpdateTitleRequest(id, fields), cancellationToken), context);

    private static async Task<IResult> DeleteTitleAsync(
        string id,
        DeleteTitleUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteTitleRequest(id), cancellationToken), context);

    private static async Task<IResult> UpdateCopyAsync(
        string id,
        string copyId,
        CopyRequestBody body,
        UpdateCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(
            await useCase.ExecuteAsync(new UpdateCopyRequest(copyId, CopyRequest(id, body)), cancellationToken),
            context);

    private static async Task<IResult> DeleteCopyAsync(
        string id,
        string copyId,
        DeleteCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteCopyRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> MarkCopyLostAsync(
        string id,
        string copyId,
        MarkCopyLostUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkCopyLostRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> MarkCopyFoundAsync(
        string id,
        string copyId,
        MarkCopyFoundUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkCopyFoundRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> MarkCopyRepairedAsync(
        string id,
        string copyId,
        MarkCopyRepairedUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new MarkCopyRepairedRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> WithdrawCopyAsync(
        string id,
        string copyId,
        WithdrawCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new WithdrawCopyRequest(id, copyId), cancellationToken), context);

    private static async Task<IResult> PutBackCopyAsync(
        string id,
        string copyId,
        PutBackCopyUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new PutBackCopyRequest(id, copyId), cancellationToken), context);

    private static AddCopyRequest CopyRequest(string id, CopyRequestBody body) =>
        new(id)
        {
            Barcode = body.Barcode,
            ShelfMark = body.ShelfMark,
            SourceId = body.SourceId,
            Price = body.Price
        };
}
