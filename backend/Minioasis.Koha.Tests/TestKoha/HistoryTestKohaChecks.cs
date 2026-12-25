using Minioasis.Application.History.Models;
using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 034, part 3, "Test Koha check", of brief 035, part 3, "Test Koha check", of brief 049, part 3,
/// "Test Koha check", and of brief 053, part 3, "Test Koha check", and the timestamps of brief 034, step 6, against the test Koha (TS-013). They run the use cases of Application with the Koha integration, as Api does. The history check creates a title with a
/// copy and a patron of the type <c>FREE</c>; it lends, renews, and returns the copy, marks it lost and found, and then
/// removes the copy and the title; the clean-up removes the patron. Koha writes the log rows only when
/// <c>CataloguingLog</c>, <c>IssueLog</c>, <c>ReturnLog</c>, and <c>RenewalLog</c> are on (<c>koha-config.md</c>). The
/// checks skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class HistoryTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Briefs_034_and_035_list_the_events_of_a_title_and_its_copy_in_each_order_and_after_their_removal()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);

        var name = $"Minioasis test Koha check of brief 034, {TestKohaTitles.UniqueBarcode()}";
        var titleId = await AddTitleAsync(host, titles, name);
        var barcode = TestKohaTitles.UniqueBarcode();
        var copyId = await AddCopyAsync(host, titleId, barcode);
        returns.CheckedOut(int.Parse(copyId, CultureInfo.InvariantCulture));
        var patronId = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var patron = await patrons.GetAsync(patronId);
        var expectedPatron = new HistoryPatronResponse(
            patronId.ToString(CultureInfo.InvariantCulture),
            patron.GetProperty("cardnumber").GetString(),
            $"{patron.GetProperty("firstname").GetString()} {patron.GetProperty("surname").GetString()}");

        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");
        var renewal = await host.Resolve<RenewLoanUseCase>()
            .ExecuteAsync(new RenewLoanRequest(patronId.ToString(CultureInfo.InvariantCulture), copyId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(renewal.IsSuccess, $"Expected a renewal, got {renewal.Error?.Definition.Code}.");
        await returns.ReturnAsync(int.Parse(copyId, CultureInfo.InvariantCulture));
        var lost = await host.Resolve<MarkCopyLostUseCase>()
            .ExecuteAsync(new MarkCopyLostRequest(titleId, copyId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(lost.IsSuccess, $"Expected the copy lost, got {lost.Error?.Definition.Code}.");
        var found = await host.Resolve<MarkCopyFoundUseCase>()
            .ExecuteAsync(new MarkCopyFoundRequest(titleId, copyId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, $"Expected the copy found, got {found.Error?.Definition.Code}.");

        // Rules 3 and 4: the events of the title and its copy, newest first, with the words' kinds, the title, the
        // barcode, and the patron of each loan, renewal, and return. The days around today cover a check that runs
        // across midnight.
        var today = TestKohaHost.Today;
        var all = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1));
        var mine = all.Events.Where(entry => entry.TitleId == titleId).ToList();
        Assert.Equal(
            [
                HistoryEventKind.MarkedFound,
                HistoryEventKind.MarkedLost,
                HistoryEventKind.Returned,
                HistoryEventKind.Renewed,
                HistoryEventKind.CheckedOut,
                HistoryEventKind.CopyAdded,
                HistoryEventKind.TitleAdded,
            ],
            mine.Select(entry => entry.Kind));
        Assert.All(mine, entry => Assert.Equal(name, entry.Title));
        Assert.Equal([barcode, barcode, barcode, barcode, barcode, barcode, null], mine.Select(entry => entry.Barcode));
        Assert.Equal([null, null, expectedPatron, expectedPatron, expectedPatron, null, null], mine.Select(entry => entry.Patron));
        Assert.All(mine, entry => Assert.Equal(TimeSpan.FromHours(8), entry.At.Offset));
        Assert.True(mine.Zip(mine.Skip(1)).All(pair => pair.First.At >= pair.Second.At), "The events are not newest first.");

        // Rule 2 and Koha's X-Total-Count: the total counts only the rows of the chosen event and days, and a day with
        // no event of the check gives none of them.
        var lostOrFound = await SearchAsync(host, ["lostOrFound"], today.AddDays(-1), today.AddDays(1));
        Assert.Equal(lostOrFound.Events.Count, lostOrFound.Total);
        Assert.Equal(
            [HistoryEventKind.MarkedFound, HistoryEventKind.MarkedLost],
            lostOrFound.Events.Where(entry => entry.TitleId == titleId).Select(entry => entry.Kind));
        Assert.All(lostOrFound.Events, entry => Assert.Contains(entry.Kind, new[] { HistoryEventKind.MarkedLost, HistoryEventKind.MarkedFound }));
        var onePerPage = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1), pageSize: 1);
        Assert.Equal(all.Total, onePerPage.Total);
        Assert.Single(onePerPage.Events);
        var tomorrow = await SearchAsync(host, [], today.AddDays(2), today.AddDays(2));
        Assert.DoesNotContain(tomorrow.Events, entry => entry.TitleId == titleId);

        // Brief 035, part 3: a search for two events returns those two and no other, and oldestFirst returns the same
        // events and total in the opposite order. Every page is read, because other checks also lend and return.
        var newestFirst = await SearchEveryPageAsync(host, ["returned", "checkedOut"], today.AddDays(-1), today.AddDays(1), "newestFirst");
        Assert.All(newestFirst, entry => Assert.Contains(entry.Kind, new[] { HistoryEventKind.Returned, HistoryEventKind.CheckedOut }));
        Assert.Equal(
            [HistoryEventKind.Returned, HistoryEventKind.CheckedOut],
            newestFirst.Where(entry => entry.TitleId == titleId).Select(entry => entry.Kind));
        var oldestFirst = await SearchEveryPageAsync(host, ["returned", "checkedOut"], today.AddDays(-1), today.AddDays(1), "oldestFirst");
        Assert.Equal(Enumerable.Reverse(newestFirst), oldestFirst);

        // Rule 4 after the removal: "Copy removed" has the barcode and no title, because the title is removed too, and
        // "Title removed" has the title and no titleId. Koha's log keeps its rows, so the loan's events stay, without the
        // title and the barcode that Koha no longer holds.
        var copyRemoved = await host.Resolve<DeleteCopyUseCase>()
            .ExecuteAsync(new DeleteCopyRequest(titleId, copyId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copyRemoved.IsSuccess, $"Expected the copy removed, got {copyRemoved.Error?.Definition.Code}.");
        var titleRemoved = await host.Resolve<DeleteTitleUseCase>()
            .ExecuteAsync(new DeleteTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(titleRemoved.IsSuccess, $"Expected the title removed, got {titleRemoved.Error?.Definition.Code}.");
        titles.Deleted(titleId);

        var removedCopies = await SearchAsync(host, ["copyRemoved"], today.AddDays(-1), today.AddDays(1));
        var removedCopy = Assert.Single(removedCopies.Events, entry => entry.Barcode == barcode);
        Assert.Equal(((string?)null, (string?)null, (HistoryPatronResponse?)null), (removedCopy.TitleId, removedCopy.Title, removedCopy.Patron));
        var removedTitles = await SearchAsync(host, ["titleRemoved"], today.AddDays(-1), today.AddDays(1));
        var removedTitle = Assert.Single(removedTitles.Events, entry => entry.Title == name);
        Assert.Equal(((string?)null, (string?)null), (removedTitle.TitleId, removedTitle.Barcode));

        var after = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1));
        Assert.DoesNotContain(after.Events, entry => entry.TitleId == titleId);
        Assert.Equal(
            [HistoryEventKind.Returned, HistoryEventKind.Renewed, HistoryEventKind.CheckedOut],
            after.Events.Where(entry => entry.Patron == expectedPatron).Select(entry => entry.Kind));
        Assert.All(
            after.Events.Where(entry => entry.Patron == expectedPatron),
            entry => Assert.Equal(((string?)null, (string?)null, (string?)null), (entry.TitleId, entry.Title, entry.Barcode)));
        Assert.True(after.Total >= all.Total + 2, $"Expected the log to keep its rows: {all.Total} before, {after.Total} after.");
        Assert.Equal(
            ["ADD", "MODIFY", "MODIFY", "DELETE"],
            await CopyRowsAsync(client, copyId));
    }

    [Fact]
    public async Task Brief_049_a_card_number_with_a_leading_zero_lists_only_its_patrons_checkout_and_return()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);

        var titleId = await AddTitleAsync(host, titles, $"Minioasis test Koha check of brief 049, {TestKohaTitles.UniqueBarcode()}");
        var barcode = TestKohaTitles.UniqueBarcode();
        var copyId = await AddCopyAsync(host, titleId, barcode);
        returns.CheckedOut(int.Parse(copyId, CultureInfo.InvariantCulture));
        var patronId = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var patron = await patrons.GetAsync(patronId);
        var cardNumber = patron.GetProperty("cardnumber").GetString()!;
        var expectedPatron = new HistoryPatronResponse(
            patronId.ToString(CultureInfo.InvariantCulture),
            cardNumber,
            $"{patron.GetProperty("firstname").GetString()} {patron.GetProperty("surname").GetString()}");

        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");
        await returns.ReturnAsync(int.Parse(copyId, CultureInfo.InvariantCulture));

        // Rules 2 and 3: the card number with a leading zero finds the new patron, whose only events are this checkout
        // and this return, and the total counts only them. Rule 4: the name is "{first name} {last name}".
        var today = TestKohaHost.Today;
        var mine = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1), cardNumber: $"0{cardNumber}");
        Assert.Equal([HistoryEventKind.Returned, HistoryEventKind.CheckedOut], mine.Events.Select(entry => entry.Kind));
        Assert.All(mine.Events, entry => Assert.Equal(expectedPatron, entry.Patron));
        Assert.All(mine.Events, entry => Assert.Equal((titleId, barcode), (entry.TitleId, entry.Barcode)));
        Assert.Equal(mine.Events.Count, mine.Total);

        // Rule 3: a title event never matches a card number.
        var titleEvents = await SearchAsync(host, ["titleAdded"], today.AddDays(-1), today.AddDays(1), cardNumber: $"0{cardNumber}");
        Assert.Equal((0, 0), (titleEvents.Total, titleEvents.Events.Count));

        // Rule 2: a card number that no patron has is patron_not_found. The test Koha gives card numbers from a counter
        // that is far below this one.
        var nobody = await host.Resolve<SearchHistoryUseCase>()
            .ExecuteAsync(new SearchHistoryRequest([], "newestFirst", null, null, "09999999999999999999", 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("history.patron_not_found", nobody.Error?.Definition.Code);
    }

    [Fact]
    public async Task Brief_053_a_title_word_and_a_barcode_in_other_letter_case_list_only_the_events_of_their_copies()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);

        // A title with a unique word and two copies. The first patron borrows and returns copy 1, the second patron
        // borrows and returns copy 1, and the first patron borrows copy 2.
        var word = TestKohaTitles.UniqueBarcode();
        var titleId = await AddTitleAsync(host, titles, $"Minioasis test Koha check of brief 053, {word}");
        var barcode1 = TestKohaTitles.UniqueBarcode();
        var copy1 = int.Parse(await AddCopyAsync(host, titleId, barcode1), CultureInfo.InvariantCulture);
        var barcode2 = TestKohaTitles.UniqueBarcode();
        var copy2 = int.Parse(await AddCopyAsync(host, titleId, barcode2), CultureInfo.InvariantCulture);
        returns.CheckedOut(copy1);
        returns.CheckedOut(copy2);
        var first = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var second = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var firstCardNumber = (await patrons.GetAsync(first)).GetProperty("cardnumber").GetString()!;

        await CheckOutAsync(host, first, barcode1);
        await returns.ReturnAsync(copy1);
        await CheckOutAsync(host, second, barcode1);
        await returns.ReturnAsync(copy1);
        await CheckOutAsync(host, first, barcode2);

        // Rules 2 and 5: the word in other letter case finds both copies, whose five circulation events and two "Copy
        // added" events are the only rows, and the total counts only them. "Title added" never matches.
        var today = TestKohaHost.Today;
        var byTitle = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1), title: $"  {word.ToLowerInvariant()} ");
        Assert.Equal(
            [
                (HistoryEventKind.CheckedOut, barcode2, first),
                (HistoryEventKind.Returned, barcode1, second),
                (HistoryEventKind.CheckedOut, barcode1, second),
                (HistoryEventKind.Returned, barcode1, first),
                (HistoryEventKind.CheckedOut, barcode1, first),
                (HistoryEventKind.CopyAdded, barcode2, (int?)null),
                (HistoryEventKind.CopyAdded, barcode1, (int?)null),
            ],
            byTitle.Events.Select(entry => (entry.Kind, entry.Barcode, PatronOf(entry))));
        Assert.All(byTitle.Events, entry => Assert.Equal(titleId, entry.TitleId));
        Assert.Equal(7, byTitle.Total);

        // Rule 2: the barcode of copy 1 in other letter case, with white space around it, finds copy 1 only.
        var byBarcode = await SearchAsync(host, [], today.AddDays(-1), today.AddDays(1), barcode: $" {barcode1.ToLowerInvariant()}\t");
        Assert.Equal(
            [HistoryEventKind.Returned, HistoryEventKind.CheckedOut, HistoryEventKind.Returned, HistoryEventKind.CheckedOut, HistoryEventKind.CopyAdded],
            byBarcode.Events.Select(entry => entry.Kind));
        Assert.All(byBarcode.Events, entry => Assert.Equal(barcode1, entry.Barcode));
        Assert.Equal(5, byBarcode.Total);

        // Rule 5 with brief 049, rule 3: the first patron's card number, the word, and "Checked out" give that patron's
        // two checkouts only.
        var mine = await SearchAsync(host, ["checkedOut"], today.AddDays(-1), today.AddDays(1), cardNumber: firstCardNumber, title: word);
        Assert.Equal(
            [(HistoryEventKind.CheckedOut, barcode2, first), (HistoryEventKind.CheckedOut, barcode1, first)],
            mine.Events.Select(entry => (entry.Kind, entry.Barcode, PatronOf(entry))));
        Assert.Equal(2, mine.Total);

        // Rule 3: a barcode that no copy has is copy_not_found.
        var nothing = await host.Resolve<SearchHistoryUseCase>()
            .ExecuteAsync(
                new SearchHistoryRequest([], "newestFirst", null, null, null, 1, 20, null, $"NOSUCH{TestKohaTitles.UniqueBarcode()}"),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("history.copy_not_found", nothing.Error?.Definition.Code);

        // The clean-up deletes the copies, the title, and the patrons, which Koha allows only after copy 2 is back.
        await returns.ReturnAsync(copy2);
    }

    [Fact]
    public async Task Step_034_6_the_title_its_copy_and_a_patron_have_kohas_dates_and_times()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);

        var titleId = await AddTitleAsync(host, titles, $"Minioasis test Koha check of brief 034, {TestKohaTitles.UniqueBarcode()}");
        var copyId = await AddCopyAsync(host, titleId, TestKohaTitles.UniqueBarcode());
        var patronId = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);

        // Decision 4: "Added" is Koha's date, and "Last modified" Koha's date-time with its offset unchanged.
        var title = await host.Resolve<GetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(title.IsSuccess, $"Expected the title, got {title.Error?.Definition.Code}.");
        var biblio = await ReadAsync(client, $"biblios/{titleId}");
        Assert.Equal(DateOnly.ParseExact(biblio.GetProperty("creation_date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), title.Value.DateAdded);
        var copy = Assert.Single(title.Value.Copies);
        Assert.Equal(copyId, copy.Id);
        var item = Assert.Single(await titles.ItemsAsync(titleId));
        Assert.Equal(DateOnly.ParseExact(item.GetProperty("acquisition_date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), copy.DateAdded);
        AssertSameMoment(item.GetProperty("timestamp").GetString()!, copy.LastModified);

        var patron = await host.Resolve<GetPatronUseCase>()
            .ExecuteAsync(new GetPatronRequest(patronId.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(patron.IsSuccess, $"Expected the patron, got {patron.Error?.Definition.Code}.");
        AssertSameMoment((await patrons.GetAsync(patronId)).GetProperty("updated_on").GetString()!, patron.Value.LastModified);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static void AssertSameMoment(string koha, DateTimeOffset? read)
    {
        var expected = DateTimeOffset.Parse(koha, CultureInfo.InvariantCulture);
        Assert.Equal(expected, read);
        Assert.Equal(expected.Offset, read!.Value.Offset);
        Assert.Equal(TimeSpan.FromHours(8), read.Value.Offset);
    }

    private static async Task<HistoryPageResponse> SearchAsync(
        TestKohaHost host,
        string[] events,
        DateOnly from,
        DateOnly to,
        int pageSize = 100,
        string order = "newestFirst",
        int page = 1,
        string? cardNumber = null,
        string? title = null,
        string? barcode = null)
    {
        var result = await host.Resolve<SearchHistoryUseCase>()
            .ExecuteAsync(
                new SearchHistoryRequest(
                    events,
                    order,
                    from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    cardNumber,
                    page,
                    pageSize,
                    title,
                    barcode),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the history, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>
    /// The events of every page of a search, in its order. Each page's total must be the same, and the pages together
    /// must hold that many events.
    /// </summary>
    private static async Task<List<HistoryEventResponse>> SearchEveryPageAsync(
        TestKohaHost host,
        string[] events,
        DateOnly from,
        DateOnly to,
        string order)
    {
        var first = await SearchAsync(host, events, from, to, order: order);
        var all = new List<HistoryEventResponse>(first.Events);
        for (var page = 2; all.Count < first.Total; page++)
        {
            var next = await SearchAsync(host, events, from, to, order: order, page: page);
            Assert.Equal(first.Total, next.Total);
            Assert.NotEmpty(next.Events);
            all.AddRange(next.Events);
        }

        Assert.Equal(first.Total, all.Count);
        return all;
    }

    private static async Task CheckOutAsync(TestKohaHost host, int patronId, string barcode)
    {
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");
    }

    /// <summary>The number of the patron of an event, or <c>null</c>.</summary>
    private static int? PatronOf(HistoryEventResponse entry) =>
        entry.Patron is { } patron ? int.Parse(patron.Id, CultureInfo.InvariantCulture) : null;

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string name)
    {
        var added = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest { Title = name, MaterialTypeId = MaterialType, NoIsbn = true, NoAuthor = true, LanguageIds = ["chi"] },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static async Task<string> AddCopyAsync(TestKohaHost host, string titleId, string barcode)
    {
        var copy = await host.Resolve<AddCopyUseCase>()
            .ExecuteAsync(new AddCopyRequest(titleId) { Barcode = barcode }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, $"Expected a copy, got {copy.Error?.Definition.Code}.");
        return copy.Value.Id;
    }

    /// <summary>Koha's own JSON of a record, read without the application.</summary>
    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    /// <summary>
    /// The actions of Koha's log rows about the copy in the module <c>CATALOGUING</c>, oldest first, read without the
    /// application with <c>listActionLogs</c> of the official contract.
    /// </summary>
    private static async Task<IReadOnlyList<string>> CopyRowsAsync(HttpClient client, string copyId)
    {
        var query = Uri.EscapeDataString("{\"module\":\"CATALOGUING\",\"object\":" + copyId + ",\"info\":{\"-like\":\"item%\"}}");
        var rows = await ReadAsync(client, $"action_logs?q={query}&_order_by=%2Baction_id&_per_page=100");
        return [.. rows.EnumerateArray().Select(row => row.GetProperty("action").GetString()!)];
    }
}
