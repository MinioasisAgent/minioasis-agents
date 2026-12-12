using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 008 against the test Koha (TS-013), for rules 2 to 6: the return of a book on loan, a book that
/// is not on loan with its <c>last_seen_date</c> unchanged, an unknown barcode, a reserved book that Koha sets aside
/// (<c>HoldsAutoFill</c> on, <c>koha-config.md</c>, section 5), and the list of recent returns with a loan whose
/// patron was deleted. They run the use cases of Application with the Koha integration, as Api does. Each check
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

        // Brief 016, rules 5 and 6: Koha's total counts every returned loan, a page continues the one before it, and a
        // page past the end is empty with the same total.
        var everyReturn = await ListRawAsync(client, "checkouts?checked_in=true&_per_page=-1");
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

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static int Checkins(TestKohaHost host) =>
        host.Api.Exchanges.Count(exchange => exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/checkins", StringComparison.Ordinal));

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<BookReturnResponse>> ReturnAsync(TestKohaHost host, string barcode) =>
        host.Resolve<IReturnBookUseCase>()
            .ExecuteAsync(new ReturnBookRequest(barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<RecentReturnsResponse> ListAsync(TestKohaHost host, int page = 1, int pageSize = 20)
    {
        var request = new ListRecentReturnsRequest(page.ToString(CultureInfo.InvariantCulture), pageSize.ToString(CultureInfo.InvariantCulture));
        var result = await host.Resolve<IListRecentReturnsUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the returns, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>The number of entries of a list that Koha returns whole, read without the application.</summary>
    private static async Task<int> ListRawAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetArrayLength();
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
