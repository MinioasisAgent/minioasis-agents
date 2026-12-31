using Minioasis.Api.Memberships.Bodies;
using Minioasis.Api.Memberships.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;

namespace Minioasis.Api.Memberships.Endpoints;

/// <summary>
/// The routes of brief 029: the possible upgrades, an upgrade, the renewal choices, and a renewal. The answer of
/// <c>listRenewalOptions</c> is the use case's response itself, whose names and values are those of the contract.
/// </summary>
internal static class MembershipEndpoints
{
    public static IEndpointRouteBuilder MapMembershipEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/patrons/{id}/membership/upgrade-options", ListUpgradeOptionsAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/membership/upgrade", UpgradeMembershipAsync);
        endpoints.MapGet("/api/v1/patrons/{id}/membership/renewal-options", ListRenewalOptionsAsync);
        endpoints.MapPost("/api/v1/patrons/{id}/membership/renewal", RenewMembershipAsync);
        return endpoints;
    }

    private static async Task<IResult> ListUpgradeOptionsAsync(
        string id,
        ListUpgradeOptionsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new MembershipOptionsRequest(id), cancellationToken), context, UpgradeOptionsBody.From);

    private static async Task<IResult> UpgradeMembershipAsync(
        string id,
        MembershipChangeRequestBody body,
        UpgradeMembershipUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ChangeMembershipRequest(id, body.PatronTypeId, body.Amount, body.DepositDifference, body.ExpiryDate);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, UpgradeResultBody.From);
    }

    private static async Task<IResult> ListRenewalOptionsAsync(
        string id,
        ListRenewalOptionsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(new MembershipOptionsRequest(id), cancellationToken), context);

    private static async Task<IResult> RenewMembershipAsync(
        string id,
        MembershipChangeRequestBody body,
        RenewMembershipUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ChangeMembershipRequest(id, body.PatronTypeId, body.Amount, body.DepositDifference, body.ExpiryDate);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, RenewalResultBody.From);
    }
}
