using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>
/// The fine so far of late books (brief 036, rule 1), read at 10:00 on <see cref="LibraryCalendars.Today"/>, 12 December
/// 2026, in Kuala Lumpur. By default no patron has a loan.
/// </summary>
internal static class LateFinesReaders
{
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(8));

    public static LateFinesSoFarReader Of(
        FakeListPatronLoansGateway? loans = null,
        FakeListLateLoansGateway? lateLoans = null,
        FakeFineEstimateGateway? estimates = null) =>
        new(
            loans ?? new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed([])),
            lateLoans ?? new FakeListLateLoansGateway(),
            new LateLoanEstimator(estimates ?? new FakeFineEstimateGateway()),
            LibraryCalendars.On(),
            new FixedTimeProvider(Now));

    /// <summary>A reader whose one patron has these current loans.</summary>
    public static LateFinesSoFarReader WithLoans(FakeFineEstimateGateway? estimates, params CurrentLoan[] loans) =>
        Of(new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(loans)), estimates: estimates);

    /// <summary>A loan of <paramref name="itemId"/> due at 23:59 on <paramref name="dueDate"/> in Kuala Lumpur.</summary>
    public static CurrentLoan LoanDue(string dueDate, int itemId = 232, decimal? price = null) =>
        LoanRecords.Loan(itemId, "2026-11-01T10:00:00+08:00", $"{dueDate}T23:59:00+08:00", price: price);
}
