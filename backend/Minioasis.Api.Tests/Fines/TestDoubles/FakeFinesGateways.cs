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
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using System.Globalization;

namespace Minioasis.Api.Tests.Fines.TestDoubles;

/// <summary>
/// Every gateway of the fines capability, answering with what the test sets and recording what reached it. The patron
/// 42 is of the category <c>M3</c>; Koha holds no staff category here.
/// </summary>
internal sealed class FakeFinesGateways :
    IGetPatronGateway, IListPatronCategoriesGateway, IPatronAccountGateway, IListPatronLoansGateway, IFineEstimateGateway
{
    private int calls;

    public PatronAccount Account { get; set; } = new(5m, 0m);

    public IReadOnlyList<CurrentLoan> Loans { get; set; } = [];

    public AccountPage<AccountCharge> Charges { get; set; } = new(0, []);

    public FinesGatewayResult<AccountCharge> Charge
    {
        get; set;
    } =
        FinesGatewayResult<AccountCharge>.Failed(FinesGatewayOutcome.ChargeNotFound);

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public decimal? PaidAmount
    {
        get; private set;
    }

    public static CurrentLoan Loan(int itemId, string dueAt) => new(
        LoanId.TryCreate(itemId + 5000, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(itemId)),
        ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)),
        itemId + 1,
        "MO-0001",
        "The Little Prince",
        DateTimeOffset.Parse("2020-01-01T10:00:00+08:00", CultureInfo.InvariantCulture),
        DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture),
        0);

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, GetPatronGatewayResult.Found(new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", "FAMILY", PatronGender.Female,
            null, null, null, null, null, null, null, null, null, null, Expired: false)));

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Record(null, ListGatewayResult<PatronCategory>.Listed([new PatronCategory("M3", "Member", 0m, IsStaff: false)]));

    public Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayResult<PatronAccount>.Read(Account));

    public Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record(patronId, FinesGatewayResult<AccountPage<AccountCharge>>.Read(Charges));
    }

    public Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayResult<AccountPage<AccountCredit>>.Read(new AccountPage<AccountCredit>(0, [])));

    public Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        Record(patronId, Charge);

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        PaidAmount = amount;
        return Record(patronId, FinesGatewayOutcome.Done);
    }

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayOutcome.Done);

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, ListPatronLoansGatewayResult.Listed(Loans));

    public Task<FinesGatewayResult<OverdueFineRules>> ReadFineRulesAsync(string categoryCode, CancellationToken cancellationToken) =>
        Record(null, FinesGatewayResult<OverdueFineRules>.Read(new OverdueFineRules(0.5m, 0, 1, false, 2m)));

    public Task<FinesGatewayResult<bool>> ReadFinesIncludeGracePeriodAsync(CancellationToken cancellationToken) =>
        Record(null, FinesGatewayResult<bool>.Read(true));

    public Task<FinesGatewayResult<IReadOnlySet<DateOnly>>> ListClosedDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Record(null, FinesGatewayResult<IReadOnlySet<DateOnly>>.Read(new HashSet<DateOnly>()));

    private Task<T> Record<T>(PatronId? patronId, T answer)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId ?? LastPatronId;
        return Task.FromResult(answer);
    }
}
