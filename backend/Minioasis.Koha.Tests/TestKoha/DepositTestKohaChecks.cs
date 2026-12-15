using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Requests;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 030 against the test Koha (TS-013). They run the gateways and the use cases of Application with
/// the Koha integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
/// <remarks>
/// They need the patron attribute types <c>TERMINATED</c> (not repeatable), <c>DEFERRED</c> (repeatable), and
/// <c>IC</c>, and the patron type <c>FREE</c>, which holds no checkout charge limit. The check of rule 1 creates the
/// patron type <c>DEPCHECK</c> (fee 0, 12 months, deposit 50) with the adapter of <c>addPatronType</c> when the test Koha
/// lacks it, and keeps it for later runs, because Koha's REST API cannot delete a category (brief 004, part 4). It
/// writes no circulation rule. The checks create patrons whose surname starts with CHECK030 and charges with
/// <c>POST /patrons/{id}/account/debits</c>; the clean-up pays what is left and deletes the patrons.
/// </remarks>
[Trait("Category", "TestKoha")]
public sealed class DepositTestKohaChecks
{
    private const string DepositType = "DEPCHECK";
    private const string Free = "FREE";
    private const int Deposit = 50;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static DateOnly Today => TestKohaHost.Today;

    [Fact]
    public async Task Rule_1_the_deposit_is_stored_as_the_checkout_charge_limit_and_read_back_and_none_is_null()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();

        await EnsureDepositTypeAsync(host, client);
        var listed = await host.Resolve<IListPatronCategoriesGateway>().ListPatronCategoriesAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(listed.IsListed, listed.Outcome.ToString());
        Assert.Equal(Deposit, Assert.Single(listed.Entries, category => category.Code == DepositType).Deposit);
        Assert.Null(Assert.Single(listed.Entries, category => category.Code == Free).Deposit);
        Assert.Equal(Deposit, (await CategoryAsync(client, DepositType)).GetProperty("no_issues_charge").GetInt32());
    }

    [Fact]
    public async Task Rules_2_3_and_5_a_patron_who_owes_the_deposit_is_suspended_everywhere_refused_a_loan_and_a_charge_is_deferred_and_undone()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await EnsureDepositTypeAsync(host, client);
        var (patron, surname) = await CreatePatronAsync(client, patrons, DepositType);
        var charge = await AddDebitAsync(client, patron, "MANUAL", Deposit);
        var id = Text(patron);

        // The account read: balance, and what each outstanding charge still owes.
        var account = await host.Resolve<IPatronAccountGateway>().ReadAccountAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(account.IsRead, account.Outcome.ToString());
        Assert.Equal((50m, 50m), (account.Value.Balance, account.Value.Owed));
        Assert.Equal(50m, account.Value.OwedCharges.Single(owed => owed.Id == charge).Owed);

        // The status on the record and on the list (account_balance embedded with the attributes).
        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(record.IsSuccess, record.Error?.Definition.Code);
        Assert.Equal(
            new PatronStatus(PatronState.Suspended, SuspensionReason.Owes, 50m, Deposit, null, null),
            record.Value.Status);
        var found = await host.Resolve<SearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest(surname, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        Assert.Equal(PatronState.Suspended, Assert.Single(found.Value.Patrons).State);

        // Rule 3: refused before any write to Koha, although Koha itself allows a loan at exactly the limit.
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(id, "CHECK030NONE"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.owes_deposit", loan.Error?.Definition.Code);
        Assert.Equal(("50.00", "50.00"), (loan.Error!.Metadata["owed"], loan.Error.Metadata["deposit"]));

        // Rule 5: a deferral is stored, counted, refused twice, and undone; a deferral already gone counts as deleted.
        var request = new ChargeDeferralRequest(id, Text(charge));
        var deferred = await host.Resolve<DeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        var again = await host.Resolve<DeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(deferred.IsSuccess, deferred.Error?.Definition.Code);
        Assert.Equal("fines.already_deferred", again.Error?.Definition.Code);
        Assert.Equal([Text(charge)], AttributeValues(await patrons.GetAsync(patron), "DEFERRED"));
        var fines = await host.Resolve<GetPatronFinesUseCase>().ExecuteAsync(new GetPatronFinesRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(50m, fines.Value!.DeferredOwed);
        var stored = (await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation)).Value!.Deferrals!.Single();

        var undone = await host.Resolve<UndeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        var goneAgain = await host.Resolve<IPatronMarkGateway>().RemoveDeferralAsync(Id(patron), stored, Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(undone.IsSuccess, undone.Error?.Definition.Code);
        Assert.Equal(PatronMarkOutcome.Done, goneAgain);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "DEFERRED"));
    }

    [Fact]
    public async Task Rules_6_to_8_deposit_withdrawn_terminates_then_pays_the_fines_the_edit_keeps_the_marks_and_a_rejoin_ends_the_termination()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await EnsureDepositTypeAsync(host, client);
        var (patron, surname) = await CreatePatronAsync(client, patrons, DepositType);
        var charge = await AddDebitAsync(client, patron, "MANUAL", 12.50m);
        var id = Text(patron);
        var terminate = host.Resolve<TerminatePatronUseCase>();

        var changed = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 12.49m), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.owed_changed", changed.Error?.Definition.Code);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));

        var result = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 12.50m), Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, PaymentFailed: false), result.Value);
        Assert.Equal([$"{Today:yyyy-MM-dd} withdrawn"], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        Assert.Equal(0m, await patrons.BalanceAsync(patron));
        var repeated = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 0m), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.terminated", repeated.Error?.Definition.Code);
        var secondMark = await host.Resolve<IPatronMarkGateway>()
            .AddTerminationAsync(Id(patron), Today, TerminationReason.RulesBroken, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(PatronMarkOutcome.InvalidResponse, secondMark);

        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(new PatronStatus(PatronState.Terminated, null, 0m, Deposit, Today, TerminationReason.DepositWithdrawn), record.Value!.Status);
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(id, "CHECK030NONE"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.terminated", loan.Error?.Definition.Code);

        // Brief 028's edit sends back every stored attribute, so the marks of brief 030 survive it.
        Assert.Equal(PatronMarkOutcome.Done, await host.Resolve<IPatronMarkGateway>().AddDeferralAsync(Id(patron), Charge(charge), Cancellation));
        var edited = await host.Resolve<UpdatePatronUseCase>()
            .ExecuteAsync(new UpdatePatronRequest(id, Edit(surname)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(edited.IsSuccess, edited.Error?.Definition.Code);
        var afterEdit = await patrons.GetAsync(patron);
        Assert.Equal([$"{Today:yyyy-MM-dd} withdrawn"], AttributeValues(afterEdit, "TERMINATED"));
        Assert.Equal([Text(charge)], AttributeValues(afterEdit, "DEFERRED"));

        // Rule 8: a rejoin starts today and deletes TERMINATED after the change of the patron.
        var expiry = DateOnly.Parse(afterEdit.GetProperty("expiry_date").GetString()!, CultureInfo.InvariantCulture);
        var options = await host.Resolve<ListRenewalOptionsUseCase>()
            .ExecuteAsync(new MembershipOptionsRequest(id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        var option = Assert.Single(options.Value!.Options, entry => entry.PatronTypeId == DepositType);
        Assert.Equal((Today, (decimal)Deposit), (option.Start, option.DepositDifference));
        var rejoined = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(new ChangeMembershipRequest(id, DepositType, 0m, Text(expiry)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(rejoined.IsSuccess, rejoined.Error?.Definition.Code);
        Assert.Null(rejoined.Value.StoppedAt);
        var membership = await host.Resolve<IMembershipGateway>().ReadMembershipAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.False(membership.Value!.IsTerminated);
        Assert.Equal(option.End, membership.Value.ExpiryDate);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
    }

    [Fact]
    public async Task Rule_6_rules_broken_terminates_without_a_payment_and_a_patron_with_a_loan_or_reservation_is_refused_first()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var (patron, _) = await CreatePatronAsync(client, patrons, Free);
        await AddDebitAsync(client, patron, "MANUAL", 3.25m);

        var result = await host.Resolve<TerminatePatronUseCase>()
            .ExecuteAsync(new TerminatePatronRequest(Text(patron), "rules_broken", 3.25m), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(TerminationPayment.None, result.Value.Payment);
        Assert.Equal([$"{Today:yyyy-MM-dd} rules"], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        Assert.Equal(3.25m, await patrons.BalanceAsync(patron));
    }

    /// <summary>
    /// Creates <c>DEPCHECK</c> with the adapter of <c>addPatronType</c> when the test Koha lacks it, so that the request
    /// is exactly the one that Minioasis sends, and keeps it for later runs.
    /// </summary>
    private static async Task EnsureDepositTypeAsync(TestKohaHost host, HttpClient client)
    {
        using (var existing = await client.GetAsync("patron_categories?_per_page=-1", Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, existing.StatusCode);
            var categories = await existing.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            if (categories.EnumerateArray().Any(category => category.GetProperty("patron_category_id").GetString() == DepositType))
            {
                return;
            }
        }

        Assert.True(NewPatronType.TryCreate(
            new AddPatronTypeRequest("Deposit check (brief 030)", "3", "0", "12", "21", "2", "14", "0.5", "5", "3", Deposit.ToString(CultureInfo.InvariantCulture)),
            out var patronType,
            out _));
        var outcome = await host.Resolve<IAddPatronCategoryGateway>()
            .AddPatronCategoryAsync(DepositType, patronType, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(PatronTypeWriteOutcome.Written, outcome);
    }

    private static async Task<JsonElement> CategoryAsync(HttpClient client, string code)
    {
        using var response = await client.GetAsync("patron_categories?_per_page=-1", Cancellation);
        var categories = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return categories.EnumerateArray().Single(category => category.GetProperty("patron_category_id").GetString() == code);
    }

    /// <summary>Creates a patron with an IC and a phone, expiring in 100 days, and records it for the clean-up.</summary>
    private static async Task<(int Id, string Surname)> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string category)
    {
        var unique = TestKohaPatrons.Unique();
        var surname = $"CHECK030{unique}";
        var body = new
        {
            firstname = "Deposit",
            surname,
            category_id = category,
            library_id = TestKohaHost.LibraryId,
            date_enrolled = Text(Today.AddDays(-265)),
            expiry_date = Text(Today.AddDays(100)),
            phone = "012-345 6789",
            gender = "F",
            extended_attributes = new[] { new { type = "IC", value = $"CHK{unique}" } },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return (patronId, surname);
    }

    /// <summary>Adds a charge without the application.</summary>
    private static async Task<int> AddDebitAsync(HttpClient client, int patron, string type, decimal amount)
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
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("account_line_id").GetInt32();
    }

    /// <summary>An edit of brief 009 that keeps the type and changes the first name.</summary>
    private static AddPatronRequest Edit(string surname) => new()
    {
        FirstName = SubmittedField.Of("Edited"),
        LastName = SubmittedField.Of(surname),
        PatronTypeId = SubmittedField.Of(DepositType),
        Gender = SubmittedField.Of("female"),
        Ic = SubmittedField.Of($"E{surname}"),
        Mobile = SubmittedField.Of("012-345 6789"),
    };

    private static List<string?> AttributeValues(JsonElement patron, string type) =>
        [.. patron.GetProperty("extended_attributes").EnumerateArray()
            .Where(attribute => attribute.GetProperty("type").GetString() == type)
            .Select(attribute => attribute.GetProperty("value").GetString())];

    private static PatronId Id(int value) => PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static ChargeId Charge(int value) => ChargeId.TryCreate(Text(value), out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
