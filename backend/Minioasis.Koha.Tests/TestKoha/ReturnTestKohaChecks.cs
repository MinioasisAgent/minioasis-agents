using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 008 against the test Koha (TS-013), for rules 2 to 6: the return of a book on loan, a book that
/// is not on loan with its <c>last_seen_date</c> unchanged, an unknown barcode, a reserved book that Koha sets aside
/// (<c>HoldsAutoFill</c> on, <c>koha-config.md</c>), and the list of recent returns with a loan whose patron was
/// deleted. Also the checks of brief 044, rules 2 to 6: the "Damaged" box and "Repaired". They run the use cases of
/// Application with the Koha integration, as Api does. Each check
/// creates its own patrons of the patron type <c>FREE</c>, its own items, and its own reservation, and deletes them.
/// They skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class ReturnTestKohaChecks
{
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_008_2_3_5_and_6_return_a_book_on_loan_once_and_list_it_also_after_the_patron_is_deleted()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        var (patronId, surname) = await CreatePatronAsync(client, patrons);
        var cardNumber = (await patrons.GetAsync(patronId)).GetProperty("cardnumber").GetString();
        await CheckOutAsync(client, record.ItemId, patronId);

        // Rules 2, 3, and 5: the barcode in lower case with white space around it returns the book with one check-in.
        var checkinsBefore = Checkins(host);
        var returned = await ReturnAsync(host, $"  {record.Barcode.ToLowerInvariant()} ");
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.Equal(checkinsBefore + 1, Checkins(host));
        var book = returned.Value;
        Assert.Equal(record.BiblioId.ToString(CultureInfo.InvariantCulture), book.BibliographicRecordId);
        Assert.Equal(record.Barcode, book.Barcode);
        Assert.Equal(record.Title, book.Title);
        Assert.Equal(new ReturnPersonResponse(patronId.ToString(CultureInfo.InvariantCulture), cardNumber, $"Return {surname}"), book.Patron);
        Assert.Null(book.Reservation);
        Assert.True(book.ReturnedAt <= DateTimeOffset.UtcNow.AddMinutes(5) && book.ReturnedAt >= DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.True(book.DueDate > book.ReturnedAt);

        // Part 5: a second scan is "not on loan" and changes nothing.
        AssertError(await ReturnAsync(host, record.Barcode), ReturnErrorDefinitions.NotOnLoan);

        // Rule 6: the return is in the list, with the patron.
        var recent = await ListAsync(host);
        var listed = Assert.Single(recent.Returns, entry => entry.Barcode == record.Barcode);
        Assert.Equal(book.Patron, listed.Patron);
        Assert.Equal((book.BibliographicRecordId, book.Title, book.ReturnedAt, book.DueDate), (listed.BibliographicRecordId, listed.Title, listed.ReturnedAt, listed.DueDate));

        // Brief 016, rules 5 and 6: Koha's total counts every ended loan that has a return time, a page continues the one before it, and a
        // page past the end is empty with the same total.
        var everyReturn = await CountReturnsAsync(client);
        Assert.Equal(everyReturn, recent.Total);
        var secondOfOne = await ListAsync(host, page: 2, pageSize: 1);
        Assert.Equal(recent.Total, secondOfOne.Total);
        if (recent.Total >= 2)
        {
            Assert.Equal(recent.Returns[1], Assert.Single(secondOfOne.Returns));
        }

        var pastTheEnd = await ListAsync(host, page: recent.Total + 1, pageSize: 1);
        Assert.Equal((recent.Total, 0), (pastTheEnd.Total, pastTheEnd.Returns.Count));

        // Rule 6: once Koha no longer holds the patron, the loan stays in the list without the patron.
        using (var deleted = await client.DeleteAsync($"patrons/{patronId}", Cancellation))
        {
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        var withoutPatron = Assert.Single((await ListAsync(host)).Returns, entry => entry.Barcode == record.Barcode);
        Assert.Null(withoutPatron.Patron);
        Assert.Equal(book.ReturnedAt, withoutPatron.ReturnedAt);
    }

    [Fact]
    public async Task Rule_008_3_a_book_not_on_loan_is_not_on_loan_and_keeps_its_last_seen_date_and_an_unknown_barcode_is_not_found()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);

        var seenBefore = await LastSeenAsync(client, record.ItemId);
        await Task.Delay(TimeSpan.FromSeconds(1.5), Cancellation);

        AssertError(await ReturnAsync(host, record.Barcode), ReturnErrorDefinitions.NotOnLoan);
        Assert.Equal(seenBefore, await LastSeenAsync(client, record.ItemId));

        AssertError(await ReturnAsync(host, $"MOABSENT{TestKohaPatrons.Unique()}"), ReturnErrorDefinitions.BookNotFound);
    }

    [Fact]
    public async Task Rule_008_4_a_reserved_book_is_set_aside_for_the_reader_in_the_same_return()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var holds = new TestKohaHolds(client);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        var (borrowerId, _) = await CreatePatronAsync(client, patrons);
        var (readerId, readerSurname) = await CreatePatronAsync(client, patrons);
        var readerCard = (await patrons.GetAsync(readerId)).GetProperty("cardnumber").GetString();
        await CheckOutAsync(client, record.ItemId, borrowerId);
        await holds.PlaceAsync(readerId, record.BiblioId);

        var checkinsBefore = Checkins(host);
        var returned = await ReturnAsync(host, record.Barcode);

        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.Equal(checkinsBefore + 1, Checkins(host));
        Assert.Equal(
            new ReservationResponse(true, null, new ReturnPersonResponse(readerId.ToString(CultureInfo.InvariantCulture), readerCard, $"Return {readerSurname}"), null),
            returned.Value.Reservation);
        Assert.Equal(borrowerId.ToString(CultureInfo.InvariantCulture), returned.Value.Patron!.Id);
        Assert.Equal("W", await holds.StatusAsync());
    }

    /// <summary>
    /// Brief 044, rules 2, 3, 5, and 6: a book on loan returned with "Damaged" ticked is marked damaged before the
    /// check-in, and the answer is damaged. A second return of the damaged copy does not mark it again. "Repaired" then
    /// clears the mark of the copy while it is on loan, and a second "Repaired" writes nothing.
    /// </summary>
    [Fact]
    public async Task Rules_044_2_3_5_and_6_a_damaged_return_marks_the_copy_first_and_repaired_clears_the_mark()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        var (patronId, _) = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, record.ItemId, patronId);

        // Rules 2 and 3: the mark, then the check-in, each sent once; Koha sets damaged_date.
        var before = host.Api.Exchanges.Count;
        var returned = await ReturnAsync(host, record.Barcode, damaged: true);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.True(returned.Value.Damaged);
        Assert.Equal(0, returned.Value.DaysLate);
        Assert.Equal(
            [$"PUT /biblios/{record.BiblioId}/items/{record.ItemId}", "POST /checkins"],
            WritesSince(host, before));
        var item = await ItemAsync(client, record.ItemId);
        Assert.Equal(1, item.GetProperty("damaged_status").GetInt32());
        Assert.Equal(JsonValueKind.String, item.GetProperty("damaged_date").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("checked_out_date").ValueKind);

        // Rule 5: Koha lends the damaged copy (decision 4); its second return with "Damaged" ticked sends no mark.
        await CheckOutAsync(client, record.ItemId, patronId);
        before = host.Api.Exchanges.Count;
        returned = await ReturnAsync(host, record.Barcode, damaged: true);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.True(returned.Value.Damaged);
        Assert.Equal(["POST /checkins"], WritesSince(host, before));

        // Rule 6: "Repaired" clears the mark of a copy on loan, and Koha sets damaged_date to null.
        await CheckOutAsync(client, record.ItemId, patronId);
        before = host.Api.Exchanges.Count;
        var repaired = await RepairedAsync(host, record.BiblioId, record.ItemId);
        Assert.True(repaired.IsSuccess, $"Expected the copy repaired, got {repaired.Error?.Definition.Code}.");
        Assert.Equal([$"PUT /biblios/{record.BiblioId}/items/{record.ItemId}"], WritesSince(host, before));
        item = await ItemAsync(client, record.ItemId);
        Assert.Equal(0, item.GetProperty("damaged_status").GetInt32());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("damaged_date").ValueKind);
        Assert.Equal(JsonValueKind.String, item.GetProperty("checked_out_date").ValueKind);

        // Rule 5: "Repaired" on a copy that is not damaged writes nothing.
        before = host.Api.Exchanges.Count;
        repaired = await RepairedAsync(host, record.BiblioId, record.ItemId);
        Assert.True(repaired.IsSuccess, $"Expected success, got {repaired.Error?.Definition.Code}.");
        Assert.Empty(WritesSince(host, before));

        // Without "Damaged", the return is unchanged: one check-in, and the answer is not damaged.
        before = host.Api.Exchanges.Count;
        returned = await ReturnAsync(host, record.Barcode);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.False(returned.Value.Damaged);
        Assert.Equal(["POST /checkins"], WritesSince(host, before));
    }

    /// <summary>
    /// Brief 044, rule 4: with "Damaged" ticked, a book that is not on loan is "not on loan" and an unknown barcode is
    /// "book not found", and nothing is written; the copy's damaged_status stays 0.
    /// </summary>
    [Fact]
    public async Task Rule_044_4_with_damaged_a_book_not_on_loan_and_an_unknown_barcode_write_nothing()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);

        var before = host.Api.Exchanges.Count;
        AssertError(await ReturnAsync(host, record.Barcode, damaged: true), ReturnErrorDefinitions.NotOnLoan);
        AssertError(await ReturnAsync(host, $"MOABSENT{TestKohaPatrons.Unique()}", damaged: true), ReturnErrorDefinitions.BookNotFound);

        Assert.Empty(WritesSince(host, before));
        Assert.Equal(0, (await ItemAsync(client, record.ItemId)).GetProperty("damaged_status").GetInt32());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// The requests other than GET after the first <paramref name="start"/> exchanges, as "METHOD path" under the API's
    /// base. The checks' own calls go through the same recording, so a check counts from just before the call it judges.
    /// </summary>
    private static List<string> WritesSince(TestKohaHost host, int start) =>
        [
            .. host.Api.Exchanges.Skip(start)
                .Where(exchange => exchange.Method != HttpMethod.Get)
                .Select(exchange => $"{exchange.Method} {exchange.Uri.AbsolutePath[(exchange.Uri.AbsolutePath.IndexOf("/api/v1", StringComparison.Ordinal) + "/api/v1".Length)..]}"),
        ];

    private static Task<ApplicationResult<Application.Titles.Responses.CopyChangedResponse>> RepairedAsync(TestKohaHost host, int titleId, int copyId) =>
        host.Resolve<MarkCopyRepairedUseCase>()
            .ExecuteAsync(
                new MarkCopyRepairedRequest(titleId.ToString(CultureInfo.InvariantCulture), copyId.ToString(CultureInfo.InvariantCulture)),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>The item as Koha holds it, read with <c>getItem</c> without the application.</summary>
    private static async Task<JsonElement> ItemAsync(HttpClient client, int itemId)
    {
        using var response = await client.GetAsync($"items/{itemId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private static int Checkins(TestKohaHost host) =>
        host.Api.Exchanges.Count(exchange => exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/checkins", StringComparison.Ordinal));

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<BookReturnResponse>> ReturnAsync(TestKohaHost host, string barcode, bool damaged = false) =>
        host.Resolve<ReturnBookUseCase>()
            .ExecuteAsync(new ReturnBookRequest(barcode, damaged), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<RecentReturnsResponse> ListAsync(TestKohaHost host, int page = 1, int pageSize = 20)
    {
        var request = new ListRecentReturnsRequest(page.ToString(CultureInfo.InvariantCulture), pageSize.ToString(CultureInfo.InvariantCulture));
        var result = await host.Resolve<ListRecentReturnsUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the returns, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>
    /// The number of ended loans that have a return time, counted here from all of Koha's ended loans, without the
    /// application and without its filter.
    /// </summary>
    private static async Task<int> CountReturnsAsync(HttpClient client)
    {
        using var response = await client.GetAsync("checkouts?checked_in=true&_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation))
            .EnumerateArray()
            .Count(loan => loan.GetProperty("checkin_date").ValueKind != JsonValueKind.Null);
    }

    /// <summary>Checks out the item with <c>addCheckout</c> from the official contract, without the application.</summary>
    private static async Task CheckOutAsync(HttpClient client, int itemId, int patronId)
    {
        using var response = await client.PostAsJsonAsync("checkouts", new
        {
            item_id = itemId,
            patron_id = patronId
        }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>The item's <c>last_seen_date</c> as Koha holds it.</summary>
    private static async Task<string?> LastSeenAsync(HttpClient client, int itemId)
    {
        using var response = await client.GetAsync($"items/{itemId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("last_seen_date").GetString();
    }

    /// <summary>Creates a patron of the patron type <see cref="PatronType"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<(int PatronId, string Surname)> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var surname = $"MORETURN{TestKohaPatrons.Unique()}";
        var body = new
        {
            firstname = "Return",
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
        return (patronId, surname);
    }
}
