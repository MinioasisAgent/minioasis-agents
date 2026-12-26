using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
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

    /// <summary>The failure that each write of a mark throws, or <c>null</c> when the marks are written.</summary>
    public KohaFailedException? MarkFailure
    {
        get; set;
    }

    /// <summary>The failure that each payment throws, or <c>null</c> when the payments are recorded.</summary>
    public KohaFailedException? PayFailure
    {
        get; set;
    }

    /// <summary>
    /// Each mark written, in order: <c>defer 153</c>, <c>undefer 7</c>, or <c>terminate 2026-12-12 DepositWithdrawn</c>,
    /// followed for the other reasons by the donated amount or the explanation in brackets.
    /// </summary>
    public IReadOnlyList<string> Marks => marks;

    public PatronAccount Account { get; set; } = new(5m, 0m, 5m, []);

    /// <summary>The deposit of the patron type M3, none unless the test sets it.</summary>
    public int? Deposit
    {
        get; set;
    }

    /// <summary>The answer of the read of every owed charge (brief 037, rule 5): one charge of 5.00 unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> OwedCharges { get; set; } = [ChargeOf(153, 5m)];

    public IReadOnlyList<CurrentLoan> Loans { get; set; } = [];

    public ListedPage<AccountCharge> Charges { get; set; } = new(0, []);

    /// <summary>The charge that the read returns; <c>null</c> is a charge that Koha does not have.</summary>
    public AccountCharge? Charge
    {
        get; set;
    }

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
        233,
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

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record<GetPatronResponse?>(patronId, new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
            null, null, null, null, null, null, null, null, null, null, Expired: false, Termination: Termination, Deferrals: Deferrals));

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken) =>
        Record<IReadOnlyList<PatronCategory>>(null, [new PatronCategory("M3", "Member", 0m, IsStaff: false, Deposit: Deposit)]);

    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, Account);

    public Task<ListedPage<AccountCharge>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record(patronId, Charges);
    }

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        Record(patronId, new ListedPage<AccountCredit>(0, []));

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        Record(patronId, Charge);

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record(patronId, OwedCharges);

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record<IReadOnlyList<AccountCharge>>(patronId, []);

    public Task PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        PaidAmount = amount;
        return Write(patronId, PayFailure);
    }

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        PaidAmount = amount;
        PaidChargeIds = chargeIds;
        return Write(patronId, PayFailure);
    }

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken) =>
        Write(patronId, failure: null);

    public Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record<IReadOnlyList<CurrentLoan>?>(patronId, Loans);

    public Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record<IReadOnlyList<StoredReservation>?>(patronId, Reservations);

    public Task AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        Mark(patronId, $"defer {chargeId}");

    public Task RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken) =>
        Mark(patronId, $"undefer {deferral.AttributeId}");

    public Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        decimal? donated,
        string? explanation,
        CancellationToken cancellationToken) =>
        Mark(patronId, FormattableString.Invariant(
            $"terminate {on:yyyy-MM-dd} {reason}{(donated is null ? "" : $" [{donated}]")}{(explanation is null ? "" : $" [{explanation}]")}"));

    private Task Mark(PatronId patronId, string mark)
    {
        lock (marks)
        {
            marks.Add(mark);
        }

        return Write(patronId, MarkFailure);
    }

    private Task Write(PatronId patronId, KohaFailedException? failure)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return failure is null ? Task.CompletedTask : Task.FromException(failure);
    }

    private Task<T> Record<T>(PatronId? patronId, T answer)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId ?? LastPatronId;
        return Task.FromResult(answer);
    }
}
