using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 036 against the test Koha (TS-013): the one <c>listCheckouts</c> request of part 3 selects the
/// loans of exactly the patrons it names, due before the cut-off, and a plain date as the cut-off answers 400. The
/// test Koha cannot make a loan late (brief 031), so the cut-off is moved after the due dates instead. The checks also
/// run the patron's page and the Patrons list with a current loan that is not late. Each check creates patrons of the
/// patron type <c>FREE</c> and its own items, returns what it lent, and deletes them all. They skip themselves when the
/// five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class LateFinesTestKohaChecks
{
    /// <summary>The patron type with no enrolment fee and no deposit that the test Koha keeps for the checks.</summary>
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Part_036_3_one_request_selects_the_loans_of_the_named_patrons_due_before_the_cut_off()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var firstBook = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var secondBook = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        var first = await CreatePatronAsync(client, patrons, Surname());
        var second = await CreatePatronAsync(client, patrons, Surname());
        var withoutLoan = await CreatePatronAsync(client, patrons, Surname());
        returns.CheckedOut(firstBook.ItemId);
        returns.CheckedOut(secondBook.ItemId);
        await LendAsync(client, first, firstBook.ItemId);
        await LendAsync(client, second, secondBook.ItemId);
        var firstDue = await DueAtAsync(client, first);
        var secondDue = await DueAtAsync(client, second);
        var gateway = host.Resolve<IListLateLoansGateway>();
        var calendar = host.Resolve<LibraryCalendar>();
        var afterBoth = calendar.StartOf(DateOnly.FromDateTime(Max(firstDue, secondDue).DateTime).AddDays(1));

        // After both due dates: exactly the two loans, each with its patron and Koha's due date-time.
        var both = await gateway.ListLateLoansAsync([Id(first), Id(second), Id(withoutLoan)], afterBoth, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(both.IsRead, both.Outcome.ToString());
        Assert.Equal(
            [(first, firstDue), (second, secondDue)],
            both.Value.Select(loan => (loan.PatronId.Value, loan.Loan.DueAt)).OrderBy(loan => loan.Value));

        // Only the named patrons: the second patron's loan is left out.
        var one = await gateway.ListLateLoansAsync([Id(first), Id(withoutLoan)], afterBoth, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal([first], one.Value!.Select(loan => loan.PatronId.Value));

        // At the start of today, which the Patrons list sends, neither loan is due yet.
        var today = await gateway.ListLateLoansAsync([Id(first), Id(second)], calendar.StartOf(calendar.Today()), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(today.IsRead, today.Outcome.ToString());
        Assert.Empty(today.Value);

        // A plain date as the cut-off answers 400, so the gateway sends a date-time.
        var plainDate = Uri.EscapeDataString(
            $$$"""{"patron_id":{"-in":[{{{first}}}]},"due_date":{"<":"{{{afterBoth:yyyy-MM-dd}}}"}}""");
        using var refused = await client.GetAsync($"checkouts?q={plainDate}&_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task Rule_036_2_a_patron_with_a_loan_that_is_not_late_stays_active_on_the_page_and_on_the_list()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var book = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        var surname = Surname();
        var patron = await CreatePatronAsync(client, patrons, surname);
        returns.CheckedOut(book.ItemId);
        await LendAsync(client, patron, book.ItemId);
        var id = patron.ToString(CultureInfo.InvariantCulture);

        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        var found = await host.Resolve<SearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest(surname, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(record.IsSuccess, record.Error?.Definition.Code);
        Assert.Equal((PatronState.Active, 0m), (record.Value.Status!.State, record.Value.Status.LateFinesSoFar));
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        Assert.Equal(PatronState.Active, Assert.Single(found.Value.Patrons).State);
    }

    private static string Surname() => $"MOLATE{TestKohaPatrons.Unique()}";

    private static DateTimeOffset Max(DateTimeOffset left, DateTimeOffset right) => left > right ? left : right;

    private static PatronId Id(int value) => PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>Checks the item out to the patron with <c>addCheckout</c>, without the application.</summary>
    private static async Task LendAsync(HttpClient client, int patronId, int itemId)
    {
        using var response = await client.PostAsJsonAsync("checkouts", new
        {
            item_id = itemId,
            patron_id = patronId
        }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>The due date-time of the patron's one loan, as Koha writes it.</summary>
    private static async Task<DateTimeOffset> DueAtAsync(HttpClient client, int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}/checkouts?_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var loans = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return DateTimeOffset.Parse(loans.EnumerateArray().Single().GetProperty("due_date").GetString()!, CultureInfo.InvariantCulture);
    }

    /// <summary>Creates a patron of the patron type <see cref="PatronType"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string surname)
    {
        var body = new
        {
            firstname = "Late",
            surname,
            category_id = PatronType,
            library_id = TestKohaHost.LibraryId,
            expiry_date = "2099-12-31",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }
}
