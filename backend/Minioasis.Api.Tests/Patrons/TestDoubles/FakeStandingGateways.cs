using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The reads of a patron's status (brief 030, rule 2): the patron's balance and the deposits of the patron types. By
/// default the patron owes nothing and Koha holds no category, so every patron is active unless expired. It also takes
/// the deposit charge of add patron (brief 060, rule 2).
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

    public Task<AccountCredit?> ReadCreditAsync(PatronId patronId, ChargeId creditId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task CreditChargeAsync(PatronId patronId, string creditType, decimal amount, int chargeId, string note, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>The charges of a new patron: the enrolment fee of 30.00 that Koha creates, unless the test sets others.</summary>
    public List<AccountCharge> OwedCharges { get; } = [ChargeOf(7, "ACCOUNT", 30m)];

    /// <summary>The failure that the charge of the deposit throws; <c>null</c> by default.</summary>
    public KohaFailedException? ChargeFailure
    {
        get; set;
    }

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AccountCharge>>(OwedCharges);

    public Task<int> AddChargeAsync(PatronId patronId, string debitType, decimal amount, string? note, CancellationToken cancellationToken)
    {
        if (ChargeFailure is not null)
        {
            return Task.FromException<int>(ChargeFailure);
        }

        OwedCharges.Add(ChargeOf(8, debitType, amount));
        return Task.FromResult(8);
    }

    /// <summary>The patron's overdue fines of books not yet returned (brief 051, rule 4).</summary>
    public IReadOnlyList<AccountCharge> UnreturnedFines { get; set; } = [];

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(UnreturnedFines);

    public Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task TakeFromDepositAsync(PatronId patronId, decimal amount, IReadOnlyList<int> chargeIds, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, string reason, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    private static AccountCharge ChargeOf(int id, string debitType, decimal amount) =>
        new(id, new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(8)), debitType, null, null, null, null, amount, amount, null, null);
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
