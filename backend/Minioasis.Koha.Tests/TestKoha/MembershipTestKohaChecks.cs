using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 029 against the test Koha (TS-013). They run the gateway and the use cases of Application with
/// the Koha integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// They need the debit type <c>UPGRADE</c> and the patron attribute types <c>NEXT_TYPE</c> and <c>TERM_FEE</c> (both not
/// repeatable) and <c>IDNUMBER</c> (<c>koha-config.md</c>), the yearly patron types <c>FREE</c> (fee 0) and <c>SPIKE</c>
/// (fee 30.00), and the monthly patron type <c>MONTHCHECK</c> (fee 10.00), which the checks of rules 3 and 11 create when the
/// test Koha lacks it and keep for later runs, as the check of brief 023 does with <c>RESCHECK</c>. They create patrons
/// whose surname starts with CHECK029; the clean-up pays what is left and deletes them.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class MembershipTestKohaChecks
{
    private const string Free = "FREE";
    private const string Spike = "SPIKE";
    private const string Monthly = "MONTHCHECK";
    private const decimal SpikeFee = 30m;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static DateOnly Today => TestKohaHost.Today;

    [Fact]
    public async Task Decision_4_koha_accepts_debits_of_upgrade_and_account_renew_and_a_payment_for_one_charge_pays_only_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patron = await CreatePatronAsync(client, patrons, Free, Today.AddDays(100));
        var gateway = host.Resolve<IPatronAccountGateway>();

        var upgrade = await gateway.AddChargeAsync(Id(patron), DebitTypes.Upgrade, 1.25m, "100 days left: 1.25 \u2212 0.00", Cancellation).WaitAsync(CheckLimit, Cancellation);
        var renewal = await gateway.AddChargeAsync(Id(patron), DebitTypes.Renewal, 2.50m, note: null, Cancellation).WaitAsync(CheckLimit, Cancellation);
        await gateway.PayChargesAsync(Id(patron), 1.25m, [upgrade], Cancellation).WaitAsync(CheckLimit, Cancellation);

        var charges = await host.Resolve<ListPatronChargesUseCase>()
            .ExecuteAsync(new ListPatronChargesRequest(patron.ToString(CultureInfo.InvariantCulture), "1", "20"), Cancellation);
        Assert.True(charges.IsSuccess, charges.Error?.Definition.Code);
        Assert.Equal(
            [
                (renewal.ToString(CultureInfo.InvariantCulture), "membership_renewal", 2.50m, 2.50m, null),
                (upgrade.ToString(CultureInfo.InvariantCulture), "membership_upgrade", 1.25m, 0m, "100 days left: 1.25 \u2212 0.00"),
            ],
            charges.Value.Charges.Select(charge => (charge.Id, charge.Kind, charge.Amount, charge.Owed, charge.Note)));
    }

    [Fact]
    public async Task Rules_7_and_9_next_type_is_booked_read_refused_twice_and_removed()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patron = await CreatePatronAsync(client, patrons, Free, Today.AddDays(100));
        var gateway = host.Resolve<IMembershipGateway>();
        var from = Today.AddDays(101);

        await gateway.BookPatronTypeAsync(Id(patron), Spike, from, Cancellation).WaitAsync(CheckLimit, Cancellation);
        var second = await Assert.ThrowsAsync<KohaFailedException>(
            () => gateway.BookPatronTypeAsync(Id(patron), Free, from, Cancellation).WaitAsync(CheckLimit, Cancellation));
        var read = await gateway.ReadMembershipAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.Same(KohaErrorDefinitions.InvalidResponse, second.Failure);
        Assert.NotNull(read);
        var booking = read.Booking!;
        Assert.Equal((Spike, from), (booking.PatronTypeId, booking.From));
        Assert.Equal($"{Spike} {from:yyyy-MM-dd}", AttributeValue(await patrons.GetAsync(patron), "NEXT_TYPE"));

        await gateway.RemoveAttributeAsync(Id(patron), booking.Id, Cancellation).WaitAsync(CheckLimit, Cancellation);
        await gateway.RemoveAttributeAsync(Id(patron), booking.Id, Cancellation).WaitAsync(CheckLimit, Cancellation);
        var after = await gateway.ReadMembershipAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.Null(after!.Booking);
    }

    [Fact]
    public async Task The_change_of_the_patron_writes_the_category_and_dates_and_keeps_every_other_value_and_attribute()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patron = await CreatePatronAsync(client, patrons, Free, Today.AddDays(100));
        var gateway = host.Resolve<IMembershipGateway>();
        await gateway.BookPatronTypeAsync(Id(patron), Spike, Today.AddDays(101), Cancellation);
        var before = await patrons.GetAsync(patron);
        var stored = await gateway.ReadMembershipAsync(Id(patron), Cancellation);

        await gateway.UpdateMembershipAsync(
                Id(patron), stored!, new MembershipUpdate(Spike, Today.AddDays(465), Today), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        var after = await patrons.GetAsync(patron);
        Assert.Equal(
            (Spike, Date(Today.AddDays(465)), Date(Today)),
            (Text(after, "category_id"), Text(after, "expiry_date"), Text(after, "date_renewed")));
        foreach (var field in new[] { "firstname", "surname", "phone", "email", "statistics_1", "date_enrolled", "cardnumber", "userid", "library_id" })
        {
            Assert.True(Text(before, field) == Text(after, field), $"{field} changed.");
        }

        Assert.Equal(Attributes(before), Attributes(after));
        Assert.Equal(2, Attributes(after).Count);
    }

    [Fact]
    public async Task Rules_1_to_5_upgrade_a_yearly_membership_to_a_dearer_yearly_type()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var expiry = Today.AddDays(199);
        var patron = await CreatePatronAsync(client, patrons, Free, expiry);
        var amount = Math.Round(SpikeFee * 200 / 365, 2, MidpointRounding.AwayFromZero);

        var options = await host.Resolve<ListUpgradeOptionsUseCase>()
            .ExecuteAsync(new MembershipOptionsRequest(patron.ToString(CultureInfo.InvariantCulture)), Cancellation);
        var spike = Assert.Single(options.Value!.Options, option => option.PatronTypeId == Spike);
        Assert.Equal((200, 0m, amount, expiry, false), (spike.DaysLeft, spike.Credit, spike.Amount, spike.ExpiryDate, spike.ExpiryChanges));

        var result = await host.Resolve<UpgradeMembershipUseCase>()
            .ExecuteAsync(Change(patron, Spike, amount, expiry), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal((Spike, expiry, amount, MembershipPayment.Recorded, (UpgradeStep?)null), (result.Value.PatronTypeId, result.Value.ExpiryDate, result.Value.Amount, result.Value.Payment, result.Value.StoppedAt));
        var record = await patrons.GetAsync(patron);
        Assert.Equal((Spike, Date(expiry)), (Text(record, "category_id"), Text(record, "expiry_date")));
        Assert.NotNull(AttributeValue(record, "IDNUMBER"));
        Assert.Equal([("UPGRADE", amount, 0m)], await DebitsAsync(client, patron));
    }

    [Fact]
    public async Task Rule_3_upgrade_a_monthly_membership_to_a_yearly_type_starts_a_new_year()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await EnsureMonthlyTypeAsync(client);
        var expiry = Today.AddDays(11);
        var patron = await CreatePatronAsync(client, patrons, Monthly, expiry);

        var result = await host.Resolve<UpgradeMembershipUseCase>()
            .ExecuteAsync(Change(patron, Spike, 26.00m, expiry), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal((Today.AddDays(364), 26.00m, MembershipPayment.Recorded), (result.Value.ExpiryDate, result.Value.Amount, result.Value.Payment));
        var record = await patrons.GetAsync(patron);
        Assert.Equal((Spike, Date(Today.AddDays(364))), (Text(record, "category_id"), Text(record, "expiry_date")));
        Assert.Equal([("UPGRADE", 26.00m, 0m)], await DebitsAsync(client, patron));
    }

    [Fact]
    public async Task Rules_6_and_7_renew_with_the_same_type_and_a_repeated_renewal_is_refused()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var expiry = Today.AddDays(30);
        var patron = await CreatePatronAsync(client, patrons, Spike, expiry);
        var renewal = host.Resolve<RenewMembershipUseCase>();

        var result = await renewal.ExecuteAsync(Change(patron, Spike, SpikeFee, expiry), Cancellation).WaitAsync(CheckLimit, Cancellation);
        var repeated = await renewal.ExecuteAsync(Change(patron, Spike, SpikeFee, expiry), Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal((expiry.AddDays(365), (string?)null, MembershipPayment.Recorded), (result.Value.ExpiryDate, result.Value.NextPatronTypeId, result.Value.Payment));
        Assert.Equal("membership.changed", repeated.Error?.Definition.Code);
        var record = await patrons.GetAsync(patron);
        Assert.Equal(
            (Spike, Date(expiry.AddDays(365)), Date(Today)),
            (Text(record, "category_id"), Text(record, "expiry_date"), Text(record, "date_renewed")));
        Assert.Equal([("ACCOUNT_RENEW", SpikeFee, 0m)], await DebitsAsync(client, patron));
    }

    [Fact]
    public async Task Rules_8_and_9_renew_with_another_type_books_it_and_the_first_read_after_its_day_switches_to_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var expiry = Today.AddDays(30);
        var patron = await CreatePatronAsync(client, patrons, Spike, expiry);
        var gateway = host.Resolve<IMembershipGateway>();

        var result = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(Change(patron, Free, 0m, expiry), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal((Free, expiry.AddDays(1), MembershipPayment.None), (result.Value.NextPatronTypeId, result.Value.NextPatronTypeFrom, result.Value.Payment));
        var renewed = await patrons.GetAsync(patron);
        Assert.Equal(
            (Spike, Date(expiry.AddDays(365)), $"{Free} {expiry.AddDays(1):yyyy-MM-dd}"),
            (Text(renewed, "category_id"), Text(renewed, "expiry_date"), AttributeValue(renewed, "NEXT_TYPE")));
        Assert.Empty(await DebitsAsync(client, patron));

        // The test cannot wait for the booked day, so it books the type again from today.
        var stored = await gateway.ReadMembershipAsync(Id(patron), Cancellation);
        await gateway.RemoveAttributeAsync(Id(patron), stored!.Booking!.Id, Cancellation);
        await gateway.BookPatronTypeAsync(Id(patron), Free, Today, Cancellation);

        var read = await host.Resolve<GetPatronUseCase>()
            .ExecuteAsync(new GetPatronRequest(patron.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(read.IsSuccess, read.Error?.Definition.Code);
        Assert.Equal((Free, (string?)null, (DateOnly?)null), (read.Value.PatronTypeId, read.Value.NextPatronTypeId, read.Value.NextPatronTypeFrom));
        var switched = await patrons.GetAsync(patron);
        Assert.Equal((Free, Date(expiry.AddDays(365))), (Text(switched, "category_id"), Text(switched, "expiry_date")));
        Assert.Null(AttributeValue(switched, "NEXT_TYPE"));
        Assert.NotNull(AttributeValue(switched, "IDNUMBER"));
    }

    [Fact]
    public async Task Rules_6_and_7_renew_an_expired_membership_from_today_with_the_new_type_at_once()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var expiry = Today.AddDays(-5);
        var patron = await CreatePatronAsync(client, patrons, Free, expiry);

        var result = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(Change(patron, Spike, SpikeFee, expiry), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal((Today.AddDays(364), (string?)null, MembershipPayment.Recorded), (result.Value.ExpiryDate, result.Value.NextPatronTypeId, result.Value.Payment));
        var record = await patrons.GetAsync(patron);
        Assert.Equal((Spike, Date(Today.AddDays(364))), (Text(record, "category_id"), Text(record, "expiry_date")));
        Assert.Null(AttributeValue(record, "NEXT_TYPE"));
        Assert.Equal([("ACCOUNT_RENEW", SpikeFee, 0m)], await DebitsAsync(client, patron));
    }

    [Fact]
    public async Task Rule_11_term_fee_holds_the_fee_paid_after_an_add_an_upgrade_and_a_renewal_that_books_a_type()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await EnsureMonthlyTypeAsync(client);

        var patron = await AddWithMinioasisAsync(host, patrons, Monthly);
        Assert.Equal(["MONTHCHECK 10.00"], TermFees(await patrons.GetAsync(patron)));

        // The membership starts today and has 30 days left, so the credit is the whole fee paid: 30.00 − 10.00.
        var upgrade = await host.Resolve<UpgradeMembershipUseCase>()
            .ExecuteAsync(Change(patron, Spike, 20.00m, Today.AddDays(29)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(upgrade.IsSuccess, upgrade.Error?.Definition.Code);
        Assert.Null(upgrade.Value.StoppedAt);
        Assert.Equal(["SPIKE 30.00"], TermFees(await patrons.GetAsync(patron)));

        var renewal = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(Change(patron, Free, 0m, Today.AddDays(364)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(renewal.IsSuccess, renewal.Error?.Definition.Code);
        Assert.Null(renewal.Value.StoppedAt);
        Assert.Equal(Free, renewal.Value.NextPatronTypeId);
        var renewed = await patrons.GetAsync(patron);
        Assert.Equal(["FREE 0.00"], TermFees(renewed));
        Assert.NotNull(AttributeValue(renewed, "IDNUMBER"));
        Assert.NotNull(AttributeValue(renewed, "NEXT_TYPE"));
    }

    [Fact]
    public async Task Rules_3_and_11_the_credit_uses_the_fee_that_term_fee_holds_and_not_the_types_fee_today()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await EnsureMonthlyTypeAsync(client);
        var patron = await CreatePatronAsync(client, patrons, Monthly, Today.AddDays(29));
        await host.Resolve<IMembershipGateway>()
            .AddPaidFeeAsync(Id(patron), new PaidFee(Monthly, 4m), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        var options = await host.Resolve<ListUpgradeOptionsUseCase>()
            .ExecuteAsync(new MembershipOptionsRequest(patron.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        var spike = Assert.Single(options.Value!.Options, option => option.PatronTypeId == Spike);
        Assert.Equal((4m, 4m, 26m), (spike.CurrentFee, spike.Credit, spike.Amount));
    }

    /// <summary>Adds a patron of the type with <c>addPatron</c> of Minioasis, and records it for the clean-up.</summary>
    private static async Task<int> AddWithMinioasisAsync(TestKohaHost host, TestKohaPatrons patrons, string category)
    {
        var unique = TestKohaPatrons.Unique();
        var surname = $"CHECK029{unique}";
        var added = await host.Resolve<AddPatronUseCase>()
            .ExecuteAsync(
                new AddPatronRequest
                {
                    FirstName = "Member",
                    LastName = surname,
                    PatronTypeId = category,
                    Gender = "female",
                    IdNumber = $"CHK{unique}",
                    Mobile = "012-345 6789",
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        foreach (var created in await patrons.FindBySurnameAsync(surname))
        {
            patrons.Created(created);
        }

        Assert.True(added.IsSuccess, added.Error?.Definition.Code);
        return int.Parse(added.Value.Id, CultureInfo.InvariantCulture);
    }

    /// <summary>The value of every attribute <c>TERM_FEE</c> that Koha holds for the patron.</summary>
    private static List<string?> TermFees(JsonElement patron) =>
        [.. Attributes(patron).Where(attribute => attribute.Item1 == "TERM_FEE").Select(attribute => attribute.Item2)];

    /// <summary>
    /// Creates a patron with <c>addPatron</c> from the official contract, with an ID, a phone, an email, and a group, and
    /// records it for the clean-up.
    /// </summary>
    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string category, DateOnly expiry)
    {
        var unique = TestKohaPatrons.Unique();
        var body = new
        {
            firstname = "Member",
            surname = $"CHECK029{unique}",
            category_id = category,
            library_id = TestKohaHost.LibraryId,
            date_enrolled = Date(expiry.AddDays(-364)),
            expiry_date = Date(expiry),
            phone = "012-345 6789",
            email = "check029@example.com",
            statistics_1 = "G1",
            extended_attributes = new[] { new { type = "IDNUMBER", value = $"CHK{unique}" } },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>Creates the monthly patron type when the test Koha lacks it, and keeps it for later runs.</summary>
    private static async Task EnsureMonthlyTypeAsync(HttpClient client)
    {
        using (var existing = await client.GetAsync("patron_categories?_per_page=-1", Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, existing.StatusCode);
            var categories = await existing.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            if (categories.EnumerateArray().Any(category => category.GetProperty("patron_category_id").GetString() == Monthly))
            {
                return;
            }
        }

        using var created = await client.PostAsJsonAsync(
            "patron_categories",
            new
            {
                patron_category_id = Monthly,
                name = "Monthly check (brief 029)",
                enrolment_period = 1,
                enrolment_fee = 10,
                category_type = "A",
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    /// <summary>
    /// Every debit of the patron with <c>listPatronDebits</c>, except the enrolment fee (<c>ACCOUNT</c>) that Koha charges
    /// when the check creates a patron of a type with a fee: its type, amount, and amount outstanding.
    /// </summary>
    private static async Task<List<(string? Type, decimal Amount, decimal Outstanding)>> DebitsAsync(HttpClient client, int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}/account/debits", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var debits = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. debits.EnumerateArray().Where(debit => debit.GetProperty("type").GetString() != "ACCOUNT").Select(debit => (
            debit.GetProperty("type").GetString(),
            debit.GetProperty("amount").GetDecimal(),
            debit.GetProperty("amount_outstanding").GetDecimal()))];
    }

    /// <summary>None of the types of these checks has a deposit, and none of the patrons holds one.</summary>
    private static ChangeMembershipRequest Change(int patronId, string patronTypeId, decimal amount, DateOnly expiry) =>
        new(patronId.ToString(CultureInfo.InvariantCulture), patronTypeId, amount, DepositDifference: 0m, Date(expiry));

    private static PatronId Id(int value) => PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? Text(JsonElement patron, string name) =>
        patron.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? AttributeValue(JsonElement patron, string type) =>
        patron.GetProperty("extended_attributes").EnumerateArray()
            .Where(attribute => attribute.GetProperty("type").GetString() == type)
            .Select(attribute => attribute.GetProperty("value").GetString())
            .FirstOrDefault();

    private static List<(string?, string?)> Attributes(JsonElement patron) =>
        [.. patron.GetProperty("extended_attributes").EnumerateArray()
            .Select(attribute => (attribute.GetProperty("type").GetString(), attribute.GetProperty("value").GetString()))
            .OrderBy(pair => pair.Item1, StringComparer.Ordinal)];
}
