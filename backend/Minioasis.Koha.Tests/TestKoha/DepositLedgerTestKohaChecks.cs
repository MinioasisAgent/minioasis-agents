using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 060 against the test Koha (TS-013). They run the use cases of Application with the Koha
/// integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
/// <remarks>
/// They need the debit types <c>UPGRADE</c>, <c>DEPOSIT</c>, <c>DEPOSIT_OUT</c>, <c>DONATION</c>, and
/// <c>DEPOSIT_KEPT</c>, the credit type <c>FROM_DEPOSIT</c>, and the patron attribute types <c>IDNUMBER</c>,
/// <c>NEXT_TYPE</c>, <c>TERMINATED</c>, and <c>TERM_FEE</c>. The checks create the patron types <c>DEPCHECK</c> and
/// <c>DEPHIGH</c> (<see cref="TestKohaDepositType"/>) when the test Koha lacks them. They create patrons whose surname
/// starts with CHECK060; the clean-up pays what is left and deletes them, but Koha keeps their entries, without a
/// patron.
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(DepositTypeCollection.Name)]
public sealed class DepositLedgerTestKohaChecks
{
    private const string Low = TestKohaDepositType.Code;
    private const string High = TestKohaDepositType.HighCode;
    private const string Explanation = "弄坏图书 é";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static DateOnly Today => TestKohaHost.Today;

    /// <summary>
    /// One patron joins with the deposit 50, upgrades to 80, renews to 50, terminates with a fine and a donation, and
    /// rejoins. After each action, the entries, the deposit held, and a balance of 0 are confirmed.
    /// </summary>
    [Fact]
    public async Task One_patron_joins_upgrades_renews_terminates_and_rejoins_and_every_movement_has_its_entries()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        await TestKohaDepositType.EnsureHighAsync(host, client);
        List<Entry> entries = [];

        var (patron, joined) = await JoinAsync(host, patrons, Low);
        Assert.Equal((EnrolmentFeePayment.Recorded, null), (joined.EnrolmentFeePayment, joined.StoppedAt));
        entries.AddRange([new("DEPOSIT", 50m), new("PAYMENT", 50m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 50m, due: 50m);

        // The membership started today, so all 365 days are left, and the fee paid is 0.
        var expiry = Today.AddDays(364);
        var upgraded = await host.Resolve<UpgradeMembershipUseCase>()
            .ExecuteAsync(new ChangeMembershipRequest(Text(patron), High, 40m, 30m, Text(expiry)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(upgraded.IsSuccess, upgraded.Error?.Definition.Code);
        Assert.Equal((MembershipPayment.Recorded, null), (upgraded.Value.Payment, upgraded.Value.StoppedAt));
        entries.AddRange([new("UPGRADE", 40m, "365 days left: 40.00 \u2212 0.00"), new("DEPOSIT", 30m), new("PAYMENT", 70m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 80m, due: 80m);

        // DEPCHECK has no fee, so the renewal only hands 30 back.
        var renewed = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(new ChangeMembershipRequest(Text(patron), Low, 0m, -30m, Text(expiry)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(renewed.IsSuccess, renewed.Error?.Definition.Code);
        Assert.Equal((MembershipPayment.None, null, Low), (renewed.Value.Payment, renewed.Value.StoppedAt, renewed.Value.NextPatronTypeId));
        entries.AddRange([new("DEPOSIT_OUT", 30m), new("FROM_DEPOSIT", 30m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 50m, due: 50m);

        await AddDebitAsync(client, patron, "MANUAL", 12.50m);
        var terminated = await TerminateAsync(host, new TerminatePatronRequest(Text(patron), "deposit_donated", 12.50m, 50m, Donated: 20m));
        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), terminated);
        entries.AddRange([new("MANUAL", 12.50m), new("DONATION", 20m), new("DEPOSIT_OUT", 17.50m), new("FROM_DEPOSIT", 50m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 0m, due: 0m);

        // The renewal booked DEPCHECK, so the patron rejoins with this type (brief 029, rule 8).
        var rejoined = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(new ChangeMembershipRequest(Text(patron), Low, 0m, 50m, Text(renewed.Value.ExpiryDate)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(rejoined.IsSuccess, rejoined.Error?.Definition.Code);
        Assert.Equal((MembershipPayment.Recorded, null), (rejoined.Value.Payment, rejoined.Value.StoppedAt));
        entries.AddRange([new("DEPOSIT", 50m), new("PAYMENT", 50m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 50m, due: 50m);

        // The donation stays in the account although the rejoining deleted TERMINATED (decision 7).
        var charges = await host.Resolve<ListPatronChargesUseCase>()
            .ExecuteAsync(new ListPatronChargesRequest(Text(patron), "1", "20"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(20m, Assert.Single(charges.Value!.Charges, charge => charge.Kind == "donation").Amount);
        Assert.Equal("365 days left: 40.00 \u2212 0.00", Assert.Single(charges.Value.Charges, charge => charge.Kind == "membership_upgrade").Note);
    }

    [Fact]
    public async Task Rule_5_after_broken_rules_the_deposit_is_kept_with_its_note_and_the_fine_stays_owed()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, _) = await JoinAsync(host, patrons, Low);
        await AddDebitAsync(client, patron, "MANUAL", 5m);

        var terminated = await TerminateAsync(host, new TerminatePatronRequest(Text(patron), "rules_broken", 5m, 50m, Explanation: Explanation));

        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), terminated);
        await AssertAccountAsync(
            host,
            client,
            patron,
            [new("DEPOSIT", 50m), new("PAYMENT", 50m), new("MANUAL", 5m, Outstanding: 5m), new("DEPOSIT_KEPT", 50m, Explanation), new("FROM_DEPOSIT", 50m)],
            held: 0m,
            due: 0m);
    }

    /// <summary>
    /// The patron joins with a fee and a deposit, which one payment of 120.00 settles, and then owes two fines of 60.00
    /// and 30.00. The deposit of 80 settles the first and a part of the second, and the payment of 10.00, which names
    /// both, the rest.
    /// </summary>
    [Fact]
    public async Task Rules_2_and_5_one_payment_covers_the_fee_and_the_deposit_and_fines_above_the_deposit_held_are_paid_by_both()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureHighAsync(host, client);

        var (patron, joined) = await JoinAsync(host, patrons, High);

        Assert.Equal((40m, EnrolmentFeePayment.Recorded, null), (joined.EnrolmentFee, joined.EnrolmentFeePayment, joined.StoppedAt));
        List<Entry> entries = [new("ACCOUNT", 40m), new("DEPOSIT", 80m), new("PAYMENT", 120m)];
        await AssertAccountAsync(host, client, patron, entries, held: 80m, due: 80m);

        await AddDebitAsync(client, patron, "MANUAL", 60m);
        await AddDebitAsync(client, patron, "MANUAL", 30m);
        var terminated = await TerminateAsync(host, new TerminatePatronRequest(Text(patron), "deposit_withdrawn", 90m, 80m));

        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, StoppedAt: null), terminated);
        entries.AddRange([new("MANUAL", 60m), new("MANUAL", 30m), new("FROM_DEPOSIT", 80m), new("PAYMENT", 10m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 0m, due: 0m);
    }

    [Fact]
    public async Task Rules_6_and_7_finish_adds_only_the_credit_that_a_hand_back_lacks_and_leaves_a_fine_owed()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, _) = await JoinAsync(host, patrons, Low);
        await AddDebitAsync(client, patron, "MANUAL", 5m);
        await AddDebitAsync(client, patron, "DEPOSIT_OUT", 20m);

        var before = await FinesAsync(host, patron);
        Assert.Equal((25m, 5m, new PatronDepositResponse(50m, 50m, 0m, Unfinished: true)), (before.Owed, before.Payable, before.Deposit));
        var refused = await SettleAsync(host, patron, -20m);
        Assert.Equal("deposits.unfinished", refused);

        Assert.Null(await FinishAsync(host, patron));

        List<Entry> entries =
            [new("DEPOSIT", 50m), new("PAYMENT", 50m), new("MANUAL", 5m, Outstanding: 5m), new("DEPOSIT_OUT", 20m), new("FROM_DEPOSIT", 20m)];
        await AssertAccountAsync(host, client, patron, entries, held: 30m, due: 50m);
        Assert.Equal("deposits.nothing_to_finish", await FinishAsync(host, patron));

        // The deposit held is now below the deposit due, so Collect takes the difference.
        Assert.Null(await SettleAsync(host, patron, 20m));
        entries.AddRange([new("DEPOSIT", 20m), new("PAYMENT", 20m)]);
        await AssertAccountAsync(host, client, patron, entries, held: 50m, due: 50m);
    }

    [Fact]
    public async Task Rules_6_and_7_finish_works_out_a_termination_that_stopped_after_its_attribute()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, _) = await JoinAsync(host, patrons, Low);
        await AddDebitAsync(client, patron, "MANUAL", 12.50m);
        await host.Resolve<IPatronMarkGateway>()
            .AddTerminationAsync(Id(patron), Today, TerminationReason.DepositDonated, 20m, null, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(new PatronDepositResponse(50m, 0m, 0m, Unfinished: true), (await FinesAsync(host, patron)).Deposit);

        Assert.Null(await FinishAsync(host, patron));

        await AssertAccountAsync(
            host,
            client,
            patron,
            [
                new("DEPOSIT", 50m), new("PAYMENT", 50m), new("MANUAL", 12.50m),
                new("DONATION", 20m), new("DEPOSIT_OUT", 17.50m), new("FROM_DEPOSIT", 50m),
            ],
            held: 0m,
            due: 0m);
        Assert.Equal("deposits.nothing_to_finish", await FinishAsync(host, patron));
    }

    /// <summary>
    /// Confirms every entry of the patron in Koha's own order, the deposit held and due, that no movement is
    /// unfinished, and that the balance is what the entries still owe.
    /// </summary>
    private static async Task AssertAccountAsync(
        TestKohaHost host,
        HttpClient client,
        int patron,
        IReadOnlyList<Entry> expected,
        decimal held,
        decimal due)
    {
        List<(int Id, Entry Entry)> stored = [];
        foreach (var list in new[] { "debits", "credits" })
        {
            using var response = await client.GetAsync($"patrons/{patron}/account/{list}?_per_page=-1", Cancellation);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var lines = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            stored.AddRange(lines.EnumerateArray().Select(line => (
                line.GetProperty("account_line_id").GetInt32(),
                new Entry(
                    line.GetProperty("type").GetString()!,
                    Math.Abs(line.GetProperty("amount").GetDecimal()),
                    line.GetProperty("internal_note").GetString() is { Length: > 0 } note ? note : null,
                    line.GetProperty("amount_outstanding").GetDecimal()))));
        }

        Assert.Equal(expected, stored.OrderBy(line => line.Id).Select(line => line.Entry));

        var fines = await FinesAsync(host, patron);
        var owed = expected.Sum(entry => entry.Outstanding);
        Assert.Equal((owed, 0m), (fines.Owed, fines.UnappliedCredit));
        Assert.Equal(new PatronDepositResponse(held, due, Unpaid: 0m, Unfinished: false), fines.Deposit);
        using var account = await client.GetAsync($"patrons/{patron}/account", Cancellation);
        Assert.Equal(owed, (await account.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("balance").GetDecimal());
    }

    /// <summary>Adds a patron with <c>addPatron</c> of Minioasis, and records it for the clean-up.</summary>
    private static async Task<(int Id, AddPatronResponse Answer)> JoinAsync(TestKohaHost host, TestKohaPatrons patrons, string type)
    {
        var unique = TestKohaPatrons.Unique();
        var surname = $"CHECK060{unique}";
        try
        {
            var added = await host.Resolve<AddPatronUseCase>()
                .ExecuteAsync(
                    new AddPatronRequest
                    {
                        FirstName = "Ledger",
                        LastName = surname,
                        PatronTypeId = type,
                        Gender = "female",
                        IdNumber = $"CHK{unique}",
                        Mobile = "012-345 6789",
                    },
                    Cancellation)
                .WaitAsync(CheckLimit, Cancellation);
            Assert.True(added.IsSuccess, added.Error?.Definition.Code);
            return (int.Parse(added.Value.Id, CultureInfo.InvariantCulture), added.Value);
        }
        finally
        {
            foreach (var created in await patrons.FindBySurnameAsync(surname))
            {
                patrons.Created(created);
            }
        }
    }

    private static async Task<TerminationResponse> TerminateAsync(TestKohaHost host, TerminatePatronRequest request)
    {
        var result = await host.Resolve<TerminatePatronUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        return result.Value;
    }

    private static async Task<PatronFinesResponse> FinesAsync(TestKohaHost host, int patron)
    {
        var fines = await host.Resolve<GetPatronFinesUseCase>()
            .ExecuteAsync(new GetPatronFinesRequest(Text(patron)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(fines.IsSuccess, fines.Error?.Definition.Code);
        return fines.Value;
    }

    /// <summary>Presses Collect or Hand back, and returns the code of the refusal, or <c>null</c>.</summary>
    private static async Task<string?> SettleAsync(TestKohaHost host, int patron, decimal difference) =>
        (await host.Resolve<SettleDepositUseCase>()
            .ExecuteAsync(new SettleDepositRequest(Text(patron), difference), Cancellation)
            .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

    /// <summary>Presses Finish, and returns the code of the refusal, or <c>null</c>.</summary>
    private static async Task<string?> FinishAsync(TestKohaHost host, int patron) =>
        (await host.Resolve<FinishDepositUseCase>()
            .ExecuteAsync(new FinishDepositRequest(Text(patron)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

    /// <summary>Adds a charge without the application.</summary>
    private static async Task AddDebitAsync(HttpClient client, int patron, string type, decimal amount)
    {
        using var response = await client.PostAsJsonAsync(
            $"patrons/{patron}/account/debits",
            new
            {
                type,
                amount,
                library_id = TestKohaHost.LibraryId
            },
            Cancellation);
        Assert.True(response.IsSuccessStatusCode, $"Koha answered {(int)response.StatusCode} to the debit.");
    }

    private static PatronId Id(int value) => PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>One debit or credit of the account, with its amount as a positive number.</summary>
    private sealed record Entry(string Type, decimal Amount, string? Note = null, decimal Outstanding = 0m);
}
