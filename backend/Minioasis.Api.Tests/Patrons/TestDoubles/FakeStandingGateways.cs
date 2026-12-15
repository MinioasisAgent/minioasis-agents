using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The reads of a patron's status (brief 030, rule 2): the patron's balance and the deposits of the patron types. By
/// default the patron owes nothing and Koha holds no category, so every patron is active unless expired.
/// </summary>
internal sealed class FakeStandingGateways : IPatronAccountGateway, IListPatronCategoriesGateway
{
    public decimal Balance
    {
        get; set;
    }

    public IReadOnlyList<PatronCategory> Categories { get; set; } = [];

    public Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<PatronAccount>.Read(
            new PatronAccount(Math.Max(Balance, 0m), Math.Max(-Balance, 0m), Balance, [])));

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ListGatewayResult<PatronCategory>.Listed(Categories));

    public Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal static class StandingServices
{
    /// <summary>Replaces the account read, and the category list unless the test's own fake answers it.</summary>
    public static void AddStanding(this IServiceCollection services, FakeStandingGateways standing, bool categories = true)
    {
        services.RemoveAll<IPatronAccountGateway>();
        services.AddSingleton<IPatronAccountGateway>(standing);
        if (categories)
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(standing);
        }
    }
}
