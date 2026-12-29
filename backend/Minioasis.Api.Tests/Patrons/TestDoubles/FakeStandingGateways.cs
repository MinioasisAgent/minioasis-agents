using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;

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

    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(
            new PatronAccount(Math.Max(Balance, 0m), Math.Max(-Balance, 0m), Balance, []));

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Categories);

    public Task<ListedPage<AccountCharge>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>The patron's overdue fines of books not yet returned (brief 051, rule 4).</summary>
    public IReadOnlyList<AccountCharge> UnreturnedFines { get; set; } = [];

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(UnreturnedFines);

    public Task PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, string reason, CancellationToken cancellationToken) =>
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
