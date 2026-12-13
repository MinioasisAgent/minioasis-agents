using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 007 against the test Koha (TS-013): rule 3, with a barcode in other letter case and a text that
/// is part of two barcodes; rule 4 with <c>already_on_loan</c>, <c>patron_expired</c>, and <c>on_loan_to_another</c>;
/// rule 7; and rule 9, with two books checked out on the same day listed with the one checked out second first, against their
/// item-number order, and a returned book left out. They run the use cases of Application with the Koha integration, as Api does. Each check creates its own patrons
/// of the patron type <c>FREE</c> and its own items, returns what it checked out, and deletes them all. They skip themselves
/// when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed partial class LoanTestKohaChecks
{
    /// <summary>The patron type with no enrolment fee that the test Koha keeps for the checks (<c>koha-config.md</c>).</summary>
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_007_3_4_7_and_9_check_out_by_exact_barcode_refuse_a_second_loan_and_list_only_current_loans()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var barcode = $"MOCOUT{TestKohaPatrons.Unique()}";
        // The item checked out first is created first, so that the item checked out second has the higher item number and rule 9's
        // order, the latest loan first, is not item-number order.
        await using var first = await TestKohaRecord.CreateAsync(client, Cancellation, barcode);
        await using var longer = await TestKohaRecord.CreateAsync(client, Cancellation, barcode + "9");
        Assert.True(longer.ItemId > first.ItemId, $"Expected item {longer.ItemId} to have a higher number than item {first.ItemId}.");
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(first.ItemId);
        returns.CheckedOut(longer.ItemId);
        var patron = await CreatePatronAsync(client, patrons, "2099-12-31");

        // Rule 3: the barcode in lower case and with white space around it finds the item with exactly that barcode,
        // and not the item whose barcode only contains it.
        var checkedOut = await CheckOutAsync(host, patron, $"  {barcode.ToLowerInvariant()} ");
        Assert.True(checkedOut.IsSuccess, $"Expected a loan, got {checkedOut.Error?.Definition.Code}.");
        Assert.Equal(first.ItemId.ToString(CultureInfo.InvariantCulture), checkedOut.Value.ItemId);
        Assert.Equal(first.BiblioId.ToString(CultureInfo.InvariantCulture), checkedOut.Value.BibliographicRecordId);
        Assert.Equal(barcode, checkedOut.Value.Barcode);
        Assert.Equal(first.Title, checkedOut.Value.Title);
        Assert.False(checkedOut.Value.Overdue);

        // Rule 7: the due date is the calendar date that Koha wrote, at Koha's own offset; the checkout date is Koha's
        // date-time with its offset unchanged (brief 034, step 6).
        var raw = Assert.Single(await RawCheckoutsAsync(client, patron));
        var checkoutDate = raw.GetProperty("checkout_date").GetString()!;
        var dueDate = raw.GetProperty("due_date").GetString()!;
        Assert.Matches(KohaDateTime(), checkoutDate);
        Assert.Matches(KohaDateTime(), dueDate);
        Assert.Equal(DateTimeOffset.Parse(checkoutDate, CultureInfo.InvariantCulture), checkedOut.Value.CheckoutDate);
        Assert.Equal(DateTimeOffset.Parse(checkoutDate, CultureInfo.InvariantCulture).Offset, checkedOut.Value.CheckoutDate.Offset);
        Assert.Equal(DateOnly.ParseExact(dueDate[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture), checkedOut.Value.DueDate);

        // Rule 3: a text that is part of both barcodes is no barcode.
        AssertError(await CheckOutAsync(host, patron, barcode[..^1]), LoanErrorDefinitions.ItemNotFound);

        // Rule 4 and part 5: the same loan again is refused as already on loan, and Koha holds one loan of it.
        AssertError(await CheckOutAsync(host, patron, barcode), LoanErrorDefinitions.AlreadyOnLoan);
        Assert.Single(await RawCheckoutsAsync(client, patron));

        // Koha records a checkout to the second, so the second loan is made at least one second after the first.
        await Task.Delay(TimeSpan.FromSeconds(1.5), Cancellation);
        var second = await CheckOutAsync(host, patron, barcode + "9");
        Assert.True(second.IsSuccess, $"Expected a loan, got {second.Error?.Definition.Code}.");

        // Rule 9: both current loans, checked out on the same day, with the one checked out second first and not in item-number order;
        // once the first book is returned, only the second.
        var both = await ListAsync(host, patron);
        Assert.Equal([longer.ItemId, first.ItemId], both.Loans.Select(loan => int.Parse(loan.ItemId, CultureInfo.InvariantCulture)));
        Assert.Equal(both.Loans[0].CheckoutDate.Date, both.Loans[1].CheckoutDate.Date);
        Assert.Equal(second.Value, both.Loans[0]);
        Assert.Equal(checkedOut.Value, both.Loans[1]);

        await returns.ReturnAsync(first.ItemId);
        var current = await ListAsync(host, patron);
        Assert.Equal(longer.ItemId.ToString(CultureInfo.InvariantCulture), Assert.Single(current.Loans).ItemId);
    }

    [Fact]
    public async Task Rule_007_4_refuses_an_expired_patron_and_a_book_on_loan_to_another_patron()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        var expired = await CreatePatronAsync(client, patrons, "2020-01-01");
        var borrower = await CreatePatronAsync(client, patrons, "2099-12-31");
        var other = await CreatePatronAsync(client, patrons, "2099-12-31");

        AssertError(await CheckOutAsync(host, expired, record.Barcode), LoanErrorDefinitions.PatronExpired);
        Assert.Empty((await ListAsync(host, expired)).Loans);

        var checkedOut = await CheckOutAsync(host, borrower, record.Barcode);
        Assert.True(checkedOut.IsSuccess, $"Expected a loan, got {checkedOut.Error?.Definition.Code}.");

        AssertError(await CheckOutAsync(host, other, record.Barcode), LoanErrorDefinitions.OnLoanToAnother);
        Assert.Empty((await ListAsync(host, other)).Loans);
        Assert.Single((await ListAsync(host, borrower)).Loans);
    }

    [Fact]
    public async Task Rule_007_2_and_9_a_patron_that_koha_does_not_have_is_not_found_on_both_routes()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        var absent = int.MaxValue.ToString(CultureInfo.InvariantCulture);

        var checkedOut = await host.Resolve<ICheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(absent, "MO-ABSENT"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        var listed = await host.Resolve<IListPatronLoansUseCase>()
            .ExecuteAsync(new ListPatronLoansRequest(absent), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        AssertError(checkedOut, PatronErrorDefinitions.NotFound);
        AssertError(listed, PatronErrorDefinitions.NotFound);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>RFC 3339 with seconds and an offset, as rule 7 reads it.</summary>
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}([+-]\d{2}:\d{2}|Z)$")]
    private static partial Regex KohaDateTime();

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<LoanResponse>> CheckOutAsync(TestKohaHost host, int patronId, string barcode) =>
        host.Resolve<ICheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<PatronLoansResponse> ListAsync(TestKohaHost host, int patronId)
    {
        var result = await host.Resolve<IListPatronLoansUseCase>()
            .ExecuteAsync(new ListPatronLoansRequest(patronId.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the loans, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>Koha's own record of the patron's current checkouts, read without the application.</summary>
    private static async Task<IReadOnlyList<JsonElement>> RawCheckoutsAsync(HttpClient client, int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}/checkouts?_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray()];
    }

    /// <summary>Creates a patron of the patron type <see cref="PatronType"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string expiryDate)
    {
        var body = new
        {
            firstname = "Loan",
            surname = $"MOLOAN{TestKohaPatrons.Unique()}",
            category_id = PatronType,
            library_id = TestKohaHost.LibraryId,
            expiry_date = expiryDate,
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
