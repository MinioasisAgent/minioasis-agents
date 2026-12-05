using Minioasis.Api.Members.Bodies;
using Minioasis.Api.Members.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.UseCases;

namespace Minioasis.Api.Members.Endpoints;

internal static class MemberEndpoints
{
    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/members", AddMemberAsync);
        endpoints.MapGet("/api/v1/members/{id}", GetMemberAsync);
        endpoints.MapGet("/api/v1/member-types", ListMemberTypesAsync);
        endpoints.MapGet("/api/v1/member-groups", ListMemberGroupsAsync);
        return endpoints;
    }

    private static async Task<IResult> AddMemberAsync(
        IAddMemberUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonAddMemberRequestMapper.ReadAsync(context.Request, cancellationToken);
        return mapper.Map(
            await useCase.ExecuteAsync(request, cancellationToken),
            context,
            MemberBody.From,
            StatusCodes.Status201Created);
    }

    private static async Task<IResult> GetMemberAsync(
        string id,
        IGetMemberUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(new GetMemberRequest(id), cancellationToken),
            context,
            MemberRecordBody.From);

    private static async Task<IResult> ListMemberTypesAsync(
        IListMemberTypesUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(cancellationToken),
            context,
            types => types.Select(MemberTypeBody.From).ToList());

    private static async Task<IResult> ListMemberGroupsAsync(
        IListMemberGroupsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(
            await useCase.ExecuteAsync(cancellationToken),
            context,
            groups => groups.Select(MemberGroupBody.From).ToList());
}
