using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>
/// The reads of a patron's status (brief 036, rule 2): the patron's balance, the deposits of the patron types, and what
/// the fine so far of late books needs. By default the patron owes nothing, has no loan, Koha holds no category, and no
/// late book is fined, so every patron is active unless expired.
/// </summary>
internal sealed class FakeStandingGateways :
    IPatronAccountGateway, IListPatronCategoriesGateway, IListPatronLoansGateway, IListLateLoansGateway, IFineEstimateGateway
{
    public decimal Balance
    {
        get; set;
    }

    public IReadOnlyList<PatronCategory> Categories { get; set; } = [];

    /// <summary>The current loans of every patron, for the patron's page and the refusals of brief 036, rule 3.</summary>
    public IReadOnlyList<CurrentLoan> Loans { get; set; } = [];

    /// <summary>The answer of the one read of the late loans of a page of the Patrons list.</summary>
    public IReadOnlyList<PatronLateLoan> LateLoans { get; set; } = [];

    /// <summary>The fine of one day; 0 means that no late book is fined.</summary>
    public decimal FinePerDay
    {
        get; set;
    }

    /// <summary>The due date-time, at 23:59 in Kuala Lumpur, of a book that is <paramref name="days"/> days late today.</summary>
    public static DateTimeOffset DueDaysAgo(int days)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).DateTime);
        return new DateTimeOffset(today.AddDays(-days).ToDateTime(new TimeOnly(23, 59)), TimeSpan.FromHours(8));
    }

    /// <summary>A current loan of item 232 due <paramref name="days"/> days ago.</summary>
    public static CurrentLoan LateLoan(int days) =>
        new(
            LoanId.TryCreate(5232, out var loanId) ? loanId : throw new InvalidOperationException(),
            ItemId.TryCreate(232, out var itemId) ? itemId : throw new InvalidOperationException(),
            233,
            "MO-0001",
            "The Little Prince",
            DueDaysAgo(days + 14),
            DueDaysAgo(days),
            0,
            Price: null);

    public Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<PatronAccount>.Read(
            new PatronAccount(Math.Max(Balance, 0m), Math.Max(-Balance, 0m), Balance, new Dictionary<int, decimal>())));

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ListGatewayResult<PatronCategory>.Listed(Categories));

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(ListPatronLoansGatewayResult.Listed(Loans));

    public Task<FinesGatewayResult<IReadOnlyList<PatronLateLoan>>> ListLateLoansAsync(
        IReadOnlyCollection<PatronId> patronIds,
        DateTimeOffset dueBefore,
        CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Read(LateLoans));

    public Task<FinesGatewayResult<OverdueFineRules>> ReadFineRulesAsync(string categoryCode, CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<OverdueFineRules>.Read(new OverdueFineRules(FinePerDay, 0, 1, false, 0m, false)));

    public Task<FinesGatewayResult<bool>> ReadFinesIncludeGracePeriodAsync(CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<bool>.Read(false));

    public Task<FinesGatewayResult<IReadOnlySet<DateOnly>>> ListClosedDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Task.FromResult(FinesGatewayResult<IReadOnlySet<DateOnly>>.Read(new HashSet<DateOnly>()));

    public Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal static class StandingServices
{
    /// <summary>
    /// Replaces the account read, the reads of the fine so far of late books, the category list unless the test's own
    /// fake answers it, and the loan list unless the test's own fake answers it.
    /// </summary>
    public static void AddStanding(this IServiceCollection services, FakeStandingGateways standing, bool categories = true, bool loans = true)
    {
        services.RemoveAll<IPatronAccountGateway>();
        services.AddSingleton<IPatronAccountGateway>(standing);
        services.RemoveAll<IListLateLoansGateway>();
        services.AddSingleton<IListLateLoansGateway>(standing);
        services.RemoveAll<IFineEstimateGateway>();
        services.AddSingleton<IFineEstimateGateway>(standing);
        if (categories)
        {
            services.RemoveAll<IListPatronCategoriesGateway>();
            services.AddSingleton<IListPatronCategoriesGateway>(standing);
        }

        if (loans)
        {
            services.RemoveAll<IListPatronLoansGateway>();
            services.AddSingleton<IListPatronLoansGateway>(standing);
        }
    }
}
