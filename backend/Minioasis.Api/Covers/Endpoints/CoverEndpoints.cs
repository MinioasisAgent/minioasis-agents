using Microsoft.Net.Http.Headers;
using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;

namespace Minioasis.Api.Covers.Endpoints;

/// <summary>
/// The four routes of a title's cover photo (brief 012, part 3). None of them calls Koha.
/// </summary>
internal static class CoverEndpoints
{
    public const string ImageContentType = "image/webp";

    public static IEndpointRouteBuilder MapCoverEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/api/v1/titles/{id}/cover", StoreTitleCoverAsync);
        endpoints.MapGet("/api/v1/titles/{id}/cover/standard", GetStandardAsync);
        endpoints.MapGet("/api/v1/titles/{id}/cover/thumbnail", GetThumbnailAsync);
        endpoints.MapDelete("/api/v1/titles/{id}/cover", DeleteTitleCoverAsync);
        return endpoints;
    }

    private static async Task<IResult> StoreTitleCoverAsync(
        string id,
        IStoreTitleCoverUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var parts = await MultipartImageBody.ReadPartsAsync(context.Request, cancellationToken);
        var request = new StoreTitleCoverRequest(id, parts?.Standard, parts?.Thumbnail);
        return mapper.MapNoContent(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static Task<IResult> GetStandardAsync(
        string id,
        IGetTitleCoverUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        GetImageAsync(new GetTitleCoverRequest(id, CoverSize.Standard), useCase, mapper, context, cancellationToken);

    private static Task<IResult> GetThumbnailAsync(
        string id,
        IGetTitleCoverUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        GetImageAsync(new GetTitleCoverRequest(id, CoverSize.Thumbnail), useCase, mapper, context, cancellationToken);

    /// <summary>
    /// Answers the stored bytes unchanged, with <c>Cache-Control: no-store</c>, so that a replaced photo never appears
    /// from the browser's cache (rule 5).
    /// </summary>
    private static async Task<IResult> GetImageAsync(
        GetTitleCoverRequest request,
        IGetTitleCoverUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapToResult(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            image =>
            {
                context.Response.Headers[HeaderNames.CacheControl] = "no-store";
                return Results.Bytes(image.Content, ImageContentType);
            });

    private static async Task<IResult> DeleteTitleCoverAsync(
        string id,
        IDeleteTitleCoverUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(await useCase.ExecuteAsync(new DeleteTitleCoverRequest(id), cancellationToken), context);
}
