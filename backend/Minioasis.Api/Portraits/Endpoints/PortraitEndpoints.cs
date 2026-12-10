using Microsoft.Net.Http.Headers;
using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.UseCases;

namespace Minioasis.Api.Portraits.Endpoints;

/// <summary>
/// The four routes of a patron's portrait (brief 018, part 3). None of them calls Koha.
/// </summary>
internal static class PortraitEndpoints
{
    public const string ImageContentType = "image/webp";

    public static IEndpointRouteBuilder MapPortraitEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/api/v1/patrons/{id}/portrait", StorePatronPortraitAsync);
        endpoints.MapGet("/api/v1/patrons/{id}/portrait/standard", GetStandardAsync);
        endpoints.MapGet("/api/v1/patrons/{id}/portrait/thumbnail", GetThumbnailAsync);
        endpoints.MapDelete("/api/v1/patrons/{id}/portrait", DeletePatronPortraitAsync);
        return endpoints;
    }

    private static async Task<IResult> StorePatronPortraitAsync(
        string id,
        IStorePatronPortraitUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var parts = await MultipartImageBody.ReadPartsAsync(context.Request, cancellationToken);
        var request = new StorePatronPortraitRequest(id, parts?.Standard, parts?.Thumbnail);
        return mapper.MapNoContent(await useCase.ExecuteAsync(request, cancellationToken), context);
    }

    private static Task<IResult> GetStandardAsync(
        string id,
        IGetPatronPortraitUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        GetImageAsync(new GetPatronPortraitRequest(id, PortraitSize.Standard), useCase, mapper, context, cancellationToken);

    private static Task<IResult> GetThumbnailAsync(
        string id,
        IGetPatronPortraitUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        GetImageAsync(new GetPatronPortraitRequest(id, PortraitSize.Thumbnail), useCase, mapper, context, cancellationToken);

    /// <summary>
    /// Answers the stored bytes unchanged, with <c>Cache-Control: no-store</c>, so that a replaced portrait never
    /// appears from the browser's cache (rule 4, as brief 012, rule 5, says for covers).
    /// </summary>
    private static async Task<IResult> GetImageAsync(
        GetPatronPortraitRequest request,
        IGetPatronPortraitUseCase useCase,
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

    private static async Task<IResult> DeletePatronPortraitAsync(
        string id,
        IDeletePatronPortraitUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.MapNoContent(
            await useCase.ExecuteAsync(new DeletePatronPortraitRequest(id), cancellationToken),
            context);
}
