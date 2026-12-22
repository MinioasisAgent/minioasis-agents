using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 045 against the test Koha (TS-013). With a copy set aside for patron B, "check out anyway"
/// checks it out to patron A; B's reservation is then first in the queue with no copy, and the copy's next check-in
/// sets it aside for B again. With a reservation in the queue, "check out anyway" checks the copy out with Koha's
/// confirmation and leaves the reservation in the queue, and an expired membership is still refused without a write.
/// They run the use case of Application with the Koha integration, as Api does. Each check creates its own patrons of
/// the patron type <c>FREE</c>, its own title and copy, and its own reservation, and deletes them all. They skip
/// themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class CheckOutAnywayTestKohaChecks
{
    /// <summary>The patron type with no enrolment fee that the test Koha keeps for the checks (<c>koha-config.md</c>).</summary>
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_045_1_to_4_a_copy_set_aside_for_b_is_checked_out_to_a_and_set_aside_for_b_again_at_its_check_in()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TestKohaHolds(client);
        returns.CheckedOut(record.ItemId);
        var borrower = await CreatePatronAsync(client, patrons, "2099-12-31");
        var reserver = await CreatePatronAsync(client, patrons, "2099-12-31");
        var earlier = await CreatePatronAsync(client, patrons, "2099-12-31");

        // Koha sets a copy aside at its check-in, so the copy is first checked out to a third patron.
        AssertLoan(await CheckOutAsync(host, earlier, record.Barcode, anyway: false));
        await holds.PlaceAsync(reserver, record.BiblioId);
        await returns.ReturnAsync(record.ItemId);
        Assert.Equal("W", await holds.StatusAsync());

        // Rule 1: without "check out anyway", the loan is refused as reserved, and the copy stays set aside.
        AssertError(await CheckOutAsync(host, borrower, record.Barcode, anyway: false), LoanErrorDefinitions.Reserved);
        Assert.Equal("W", await holds.StatusAsync());

        // Rules 2 to 4: the reservation is put back first in the queue, and the copy is checked out to the borrower.
        var loan = AssertLoan(await CheckOutAsync(host, borrower, record.Barcode, anyway: true));
        Assert.Equal(record.ItemId.ToString(CultureInfo.InvariantCulture), loan.ItemId);
        Assert.Equal(record.ItemId, Assert.Single(await RawCheckoutsAsync(client, borrower)).GetProperty("item_id").GetInt32());
        await AssertFirstInQueueWithoutCopyAsync(holds);

        // Decision 2: the next check-in sets the copy aside for the reserver again.
        await returns.ReturnAsync(record.ItemId);
        var hold = await holds.ReadAsync();
        Assert.Equal("W", hold.GetProperty("status").GetString());
        Assert.Equal(record.ItemId, hold.GetProperty("item_id").GetInt32());
    }

    [Fact]
    public async Task Rules_045_2_and_4_a_reservation_in_the_queue_is_overridden_but_an_expired_membership_is_refused_without_a_write()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TestKohaHolds(client);
        returns.CheckedOut(record.ItemId);
        var borrower = await CreatePatronAsync(client, patrons, "2099-12-31");
        var expired = await CreatePatronAsync(client, patrons, "2020-01-01");
        var reserver = await CreatePatronAsync(client, patrons, "2099-12-31");
        await holds.PlaceAsync(reserver, record.BiblioId);
        await AssertFirstInQueueWithoutCopyAsync(holds);

        // Rule 2: another block refuses with its row, and nothing is written.
        AssertError(await CheckOutAsync(host, expired, record.Barcode, anyway: true), LoanErrorDefinitions.PatronExpired);
        Assert.Empty(await RawCheckoutsAsync(client, expired));
        await AssertFirstInQueueWithoutCopyAsync(holds);

        // Rule 1: without "check out anyway", the reservation in the queue refuses the loan.
        AssertError(await CheckOutAsync(host, borrower, record.Barcode, anyway: false), LoanErrorDefinitions.Reserved);

        // Rule 4: the copy is checked out with Koha's confirmation, and the reservation stays first in the queue.
        AssertLoan(await CheckOutAsync(host, borrower, record.Barcode, anyway: true));
        Assert.Equal(record.ItemId, Assert.Single(await RawCheckoutsAsync(client, borrower)).GetProperty("item_id").GetInt32());
        await AssertFirstInQueueWithoutCopyAsync(holds);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The reservation is in the queue, first, and not set aside on any copy.</summary>
    private static async Task AssertFirstInQueueWithoutCopyAsync(TestKohaHolds holds)
    {
        var hold = await holds.ReadAsync();
        Assert.Equal(JsonValueKind.Null, hold.GetProperty("status").ValueKind);
        Assert.Equal(1, hold.GetProperty("priority").GetInt32());
        Assert.Equal(JsonValueKind.Null, hold.GetProperty("item_id").ValueKind);
    }

    private static LoanResponse AssertLoan(ApplicationResult<LoanResponse> result)
    {
        Assert.True(result.IsSuccess, $"Expected a loan, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static void AssertError(ApplicationResult<LoanResponse> result, ApplicationErrorDefinition expected) =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<LoanResponse>> CheckOutAsync(TestKohaHost host, int patronId, string barcode, bool anyway) =>
        host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode, anyway), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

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
            firstname = "Anyway",
            surname = $"MOANYWAY{TestKohaPatrons.Unique()}",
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
