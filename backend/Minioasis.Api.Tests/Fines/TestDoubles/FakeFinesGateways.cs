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
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using System.Globalization;

namespace Minioasis.Api.Tests.Fines.TestDoubles;

/// <summary>
/// Every gateway of the fines capability, answering with what the test sets and recording what reached it. The patron
/// 42 is of the category <c>M3</c>; Koha holds no staff category here.
/// </summary>
internal sealed class FakeFinesGateways :
    IGetPatronGateway, IListPatronCategoriesGateway, IPatronAccountGateway, IListPatronLoansGateway,
    IListPatronReservationsGateway, IPatronMarkGateway
{
    private readonly List<string> marks = [];
    private int calls;

    /// <summary>The patron's attributes <c>DEFERRED</c> (brief 030, rule 5).</summary>
    public IReadOnlyList<PatronDeferral> Deferrals { get; set; } = [];

    public PatronTermination? Termination
    {
        get; set;
    }

    public IReadOnlyList<StoredReservation> Reservations { get; set; } = [];

    public PatronMarkOutcome MarkOutcome { get; set; } = PatronMarkOutcome.Done;

    public FinesGatewayOutcome PayOutcome { get; set; } = FinesGatewayOutcome.Done;

    /// <summary>Each mark written, in order: <c>defer 153</c>, <c>undefer 7</c>, or <c>terminate 2026-12-12 RulesBroken</c>.</summary>
    public IReadOnlyList<string> Marks => marks;

    public PatronAccount Account { get; set; } = new(5m, 0m, 5m, []);

    /// <summary>The answer of the read of every owed charge (brief 037, rule 5): one charge of 5.00 unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> OwedCharges { get; set; } = [ChargeOf(153, 5m)];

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

    /// <summary>The charges that the last payment of <c>payFines</c> named (brief 037, rule 5).</summary>
    public IReadOnlyList<int>? PaidChargeIds
    {
        get; private set;
    }

    /// <summary>A charge, still on loan when it has <paramref name="checkoutId"/> (brief 037, rule 2).</summary>
    public static AccountCharge ChargeOf(int id, decimal owed, int? checkoutId = null) => new(
        id,
        DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture),
        "OVERDUE",
        232,
        "The Little Prince",
        "MO-0001",
        owed,
        owed,
        checkoutId is null ? "RETURNED" : "UNRETURNED",
        checkoutId);

    public static CurrentLoan Loan(int itemId, string dueAt, decimal? price = null) => new(
        LoanId.TryCreate(itemId + 5000, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(itemId)),
        ItemId.TryCreate(itemId, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(itemId)),
        itemId + 1,
        "MO-0001",
        "The Little Prince",
        DateTimeOffset.Parse("2020-01-01T10:00:00+08:00", CultureInfo.InvariantCulture),
        DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture),
        0,
        price);

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, GetPatronGatewayResult.Found(new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
            null, null, null, null, null, null, null, null, null, null, Expired: false, Termination: Termination, Deferrals: Deferrals)));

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

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayResult<IReadOnlyList<AccountCharge>>.Read(OwedCharges));

    public Task<FinesGatewayResult<IReadOnlyList<AccountCharge>>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayResult<IReadOnlyList<AccountCharge>>.Read([]));

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        PaidAmount = amount;
        return Record(patronId, PayOutcome);
    }

    public Task<FinesGatewayOutcome> PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        PaidAmount = amount;
        PaidChargeIds = chargeIds;
        return Record(patronId, PayOutcome);
    }

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        Record(patronId, FinesGatewayOutcome.Done);

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, ListPatronLoansGatewayResult.Listed(Loans));

    public Task<ListPatronReservationsGatewayResult> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, ListPatronReservationsGatewayResult.Listed(Reservations));

    public Task<PatronMarkOutcome> AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        Mark(patronId, $"defer {chargeId}");

    public Task<PatronMarkOutcome> RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken) =>
        Mark(patronId, $"undefer {deferral.AttributeId}");

    public Task<PatronMarkOutcome> AddTerminationAsync(PatronId patronId, DateOnly on, TerminationReason reason, CancellationToken cancellationToken) =>
        Mark(patronId, $"terminate {on:yyyy-MM-dd} {reason}");

    private Task<PatronMarkOutcome> Mark(PatronId patronId, string mark)
    {
        lock (marks)
        {
            marks.Add(mark);
        }

        return Record(patronId, MarkOutcome);
    }

    private Task<T> Record<T>(PatronId? patronId, T answer)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId ?? LastPatronId;
        return Task.FromResult(answer);
    }
}
