using Minioasis.Api.Patrons.Bodies;
using Minioasis.Api.Patrons.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;

namespace Minioasis.Api.Patrons.Endpoints;

internal static class PatronEndpoints
{
    public static IEndpointRouteBuilder MapPatronEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/patrons", AddPatronAsync);
        endpoints.MapPost("/api/v1/patrons/search", SearchPatronsAsync);
        endpoints.MapGet("/api/v1/patrons/{id}", GetPatronAsync);
        endpoints.MapPut("/api/v1/patrons/{id}", UpdatePatronAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/termination", TerminatePatronAsync);
        endpoints.MapGet("/api/v1/patron-types", ListPatronTypesAsync);
        endpoints.MapPost("/api/v1/patron-types", AddPatronTypeAsync);
        endpoints.MapPut("/api/v1/patron-types/{id}/limits", SetPatronTypeLimitsAsync);
        return endpoints;
    }

    private static async Task<IResult> AddPatronAsync(
        IAddPatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonAddPatronRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            PatronBody.From,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> SearchPatronsAsync(
        ISearchPatronsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonSearchPatronsRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, PatronSearchResultBody.From);
    }

    private static async Task<IResult> GetPatronAsync(
        string id,
        IGetPatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(new GetPatronRequest(id), cancellationToken),
            context,
            PatronRecordBody.From);

    private static async Task<IResult> UpdatePatronAsync(
        string id,
        IUpdatePatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var fields = await JsonAddPatronRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.MapNoContent(await useCase.ExecuteAsync(new UpdatePatronRequest(id, fields), cancellationToken), context);
    }

    private static async Task<IResult> TerminatePatronAsync(
        string id,
        ITerminatePatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonTerminatePatronRequestMapper.ReadAsync(id, context.Request, cancellationToken);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, TerminationResultBody.From);
    }

    private static async Task<IResult> ListPatronTypesAsync(
        IListPatronTypesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(cancellationToken),
            context,
            types => types.Select(PatronTypeBody.From).ToList());

    private static async Task<IResult> AddPatronTypeAsync(
        IAddPatronTypeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonPatronTypeRequestMapper.ReadAddAsync(context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            PatronTypeBody.From,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> SetPatronTypeLimitsAsync(
        string id,
        ISetPatronTypeLimitsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonPatronTypeRequestMapper.ReadSetLimitsAsync(id, context.Request, cancellationToken);
        return mapper.MapNoContent(await useCase.ExecuteAsync(request, cancellationToken), context);
    }
}
