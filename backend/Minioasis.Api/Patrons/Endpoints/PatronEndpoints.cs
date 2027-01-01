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
        AddPatronRequest request,
        AddPatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            PatronBody.From,
            StatusCodes.Status201Created);

    private static async Task<IResult> SearchPatronsAsync(
        SearchPatronsRequest request,
        SearchPatronsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, PatronSearchResultBody.From);

    private static async Task<IResult> GetPatronAsync(
        string id,
        GetPatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(new GetPatronRequest(id), cancellationToken),
            context,
            PatronRecordBody.From);

    private static async Task<IResult> UpdatePatronAsync(
        string id,
        PatronUpdateRequestBody body,
        UpdatePatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var fields = new AddPatronRequest
        {
            FirstName = body.FirstName,
            LastName = body.LastName,
            ChineseName = body.ChineseName,
            Gender = body.Gender,
            IdNumber = body.IdNumber,
            Mobile = body.Mobile,
            Email = body.Email,
            AddressLine1 = body.AddressLine1,
            AddressLine2 = body.AddressLine2,
            City = body.City,
            State = body.State,
            Postcode = body.Postcode,
            Country = body.Country,
            Note = body.Note,
        };
        return mapper.MapNoContent(await useCase.ExecuteAsync(new UpdatePatronRequest(id, fields), cancellationToken), context);
    }

    private static async Task<IResult> TerminatePatronAsync(
        string id,
        TerminatePatronRequestBody body,
        TerminatePatronUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(new TerminatePatronRequest(id, body.Reason, body.Owed, body.Held, body.Donated, body.Explanation), cancellationToken),
            context,
            TerminationResultBody.From);

    private static async Task<IResult> ListPatronTypesAsync(
        ListPatronTypesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(cancellationToken),
            context,
            types => types.Select(PatronTypeBody.From).ToList());

    private static async Task<IResult> AddPatronTypeAsync(
        AddPatronTypeRequest request,
        AddPatronTypeUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            PatronTypeBody.From,
            StatusCodes.Status201Created);

    private static async Task<IResult> SetPatronTypeLimitsAsync(
        string id,
        PatronTypeLimitsRequestBody body,
        SetPatronTypeLimitsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new SetPatronTypeLimitsRequest(
            id,
            body.BookLimit,
            body.LoanDays,
            body.Renewals,
            body.RenewalDays,
            body.FinePerDay,
            body.ReservationsAllowed,
            body.PickupDays);
        return mapper.MapNoContent(await useCase.ExecuteAsync(request, cancellationToken), context);
    }
}
