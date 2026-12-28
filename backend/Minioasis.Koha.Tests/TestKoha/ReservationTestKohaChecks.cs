using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 023 against the test Koha (TS-013), through the use cases, the adapters, and the application's
/// handlers, as Api resolves them. The first check covers rule 4 with a reservation placed while a copy is on the shelf
/// and with a second reservation, rule 10 with that title in <c>listReservationsToFetch</c>, rule 11 with
/// <c>setAsideCopy</c> on that copy and a second press that is refused, a lost copy refused the same way with its
/// <c>lost_status</c> unchanged, rule 5 with a renewal of a loan of the title while the reservation waits, a reservation
/// when every copy is on loan, rule 6 for <c>tooManyReserves</c> with a patron type that allows one reservation, rule 7
/// for another patron's reservation and for one that is ready for pickup, a return that makes a book ready for pickup
/// with the patron type's pickup days and its row in <c>listReadyReservations</c>, and check-outs that fill the
/// reservations. A second check shows that rule 4 and brief 039 read only the holds of the title itself, a third
/// checks brief 045, rule 6, and a fourth checks rule 3 with a copy that is not for loan.
/// </summary>
/// <remarks>
/// Koha's REST API cannot delete a patron category (brief 004, part 4), so the checks keep the category
/// <see cref="Category"/> for themselves: they create the category when the test Koha lacks it, and set only that
/// category's rules, through <c>setPatronTypeLimits</c>. They never change the default rule or a system preference, and
/// rely on the test Koha's <c>HoldsAutoFill</c> (<c>koha-config.md</c>). They create their own patrons, titles, and
/// copies, and the clean-up deletes the reservations, returns the copies, and deletes the copies, the titles, and the
/// patrons. They skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class ReservationTestKohaChecks
{
    /// <summary>The patron category that this check keeps in the test Koha for itself.</summary>
    private const string Category = "RESCHECK";

    /// <summary>The pickup days of <see cref="Category"/>, unlike the test Koha's <c>ReservesMaxPickUpDelay</c> of 7.</summary>
    private const int PickupDays = 4;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_023_4_to_7_10_and_11_reserve_on_the_shelf_set_aside_renew_list_and_fill_reservations()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TitleHolds(client);

        // Step 10: the patron type allows one reservation and one renewal, and sets the book aside for four days.
        await PreparePatronTypeAsync(host, client);
        var types = await host.Resolve<ListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        var type = Assert.Single(types.Value!, candidate => candidate.Id == Category);
        Assert.Equal((1, PickupDays), (type.ReservationsAllowed, type.PickupDays));

        var borrower = await CreatePatronAsync(client, patrons);
        var reader = await CreatePatronAsync(client, patrons);
        var other = await CreatePatronAsync(client, patrons);
        var third = await CreatePatronAsync(client, patrons);
        var title = await CreateTitleAsync(titles, holds, copies: 3);
        var (shelfCopy, lostCopy, lentCopy) = (title.Copies[0], title.Copies[1], title.Copies[2]);
        await CheckOutAsync(client, returns, lentCopy.ItemId, borrower.Id);

        // Rule 4: a reservation is placed while two copies are on the shelf, first in the queue, as non-priority (rule 5),
        // and the answer says that a copy is on the shelf.
        var placed = await PlaceAsync(host, reader.Id, title.Id);
        Assert.True(placed.IsSuccess, $"Expected the reservation, got {placed.Error?.Definition.Code}.");
        var reservation = placed.Value;
        Assert.Equal(
            (title.Id, title.Name, "queued", (int?)1, true),
            (reservation.TitleId, reservation.Title, reservation.State, reservation.QueuePosition, reservation.CopyOnShelf));
        var hold = Assert.Single(await RawHoldsAsync(client, title.Id));
        Assert.True(hold.GetProperty("non_priority").GetBoolean(), "Koha did not record the reservation as non-priority.");

        // Rule 4: a second reservation of the same title is refused by Minioasis, without a write.
        AssertError(await PlaceAsync(host, reader.Id, title.Id), "reservations.already_reserved");
        Assert.Equal(1, HoldWrites(host));

        // Rule 10: the title is in the list to fetch with both copies on the shelf and the reader.
        var toFetch = await FindToFetchAsync(host, title.Id);
        Assert.NotNull(toFetch);
        Assert.Equal(
            new[] { shelfCopy.Barcode, lostCopy.Barcode }.Order(StringComparer.Ordinal),
            toFetch.Barcodes.Order(StringComparer.Ordinal));
        Assert.Equal((title.Name, reader.Id.ToString(CultureInfo.InvariantCulture), reader.CardNumber), (toFetch.Title, toFetch.Patron?.Id, toFetch.Patron?.CardNumber));

        // Rule 5 and decision 11: the borrower renews the loan of the title while the reservation waits.
        var renewed = await host.Resolve<RenewLoanUseCase>()
            .ExecuteAsync(
                new RenewLoanRequest(borrower.Id.ToString(CultureInfo.InvariantCulture), lentCopy.ItemId.ToString(CultureInfo.InvariantCulture)),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(renewed.IsSuccess, $"Expected the renewal, got {renewed.Error?.Definition.Code}.");

        // Rule 11: a lost copy is refused without a write, and Koha keeps its lost status.
        await ChangeItemAsync(client, title.Id, lostCopy.ItemId, new
        {
            lost_status = 1
        });
        AssertError(await SetAsideAsync(host, lostCopy.Barcode), "reservations.cannot_set_aside");
        Assert.Equal(1, (await RawItemAsync(client, lostCopy.ItemId)).GetProperty("lost_status").GetInt32());
        Assert.Equal(0, CheckIns(host));

        // Rule 11: the copy on the shelf is set aside for the reader; a second press is refused without a write.
        var setAside = await SetAsideAsync(host, $" {shelfCopy.Barcode} ");
        Assert.True(setAside.IsSuccess, $"Expected the copy to be set aside, got {setAside.Error?.Definition.Code}.");
        Assert.Equal(
            (shelfCopy.Barcode, reader.Id.ToString(CultureInfo.InvariantCulture), reader.CardNumber, $"Reserve {reader.Surname}"),
            (setAside.Value.Barcode, setAside.Value.Patron?.Id, setAside.Value.Patron?.CardNumber, setAside.Value.Patron?.Name));
        AssertError(await SetAsideAsync(host, shelfCopy.Barcode), "reservations.cannot_set_aside");
        Assert.Equal(1, CheckIns(host));
        var ready = Assert.Single(await ListAsync(host, reader.Id));
        Assert.Equal((reservation.Id, "readyForPickup", shelfCopy.Barcode), (ready.Id, ready.State, ready.Barcode));

        // Rule 10: the title has no copy on the shelf any more, so it has left the list to fetch.
        Assert.Null(await FindToFetchAsync(host, title.Id));

        // The set-aside book is in the list of books ready for pickup, with the patron type's pickup days.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var readyRow = await FindReadyAsync(host, reservation.Id);
        Assert.Equal((title.Id, shelfCopy.Barcode, reader.CardNumber), (readyRow.TitleId, readyRow.Barcode, readyRow.Patron?.CardNumber));
        Assert.NotNull(readyRow.ReadySince);
        Assert.InRange(readyRow.ReadySince.Value, today.AddDays(-1), today.AddDays(1));
        Assert.Equal(readyRow.ReadySince.Value.AddDays(PickupDays), readyRow.LastDay);

        // Rule 7: a reservation that is ready for pickup is not cancelled, and another patron cannot cancel it.
        var writesBefore = HoldWrites(host);
        AssertError(await CancelAsync(host, reader.Id, reservation.Id), "reservations.ready_for_pickup");
        AssertError(await CancelAsync(host, other.Id, reservation.Id), "reservations.not_found");
        Assert.Equal(writesBefore, HoldWrites(host));

        // A reservation when every copy is on loan: the other patron reserves a second title whose one copy is lent.
        var secondTitle = await CreateTitleAsync(titles, holds, copies: 1);
        var secondCopy = secondTitle.Copies[0];
        await CheckOutAsync(client, returns, secondCopy.ItemId, borrower.Id);
        var otherPlaced = await PlaceAsync(host, other.Id, secondTitle.Id);
        Assert.True(otherPlaced.IsSuccess, $"Expected the other patron's reservation, got {otherPlaced.Error?.Definition.Code}.");
        Assert.Equal(((int?)1, false), (otherPlaced.Value.QueuePosition, otherPlaced.Value.CopyOnShelf));

        // Rule 6: the patron type allows one reservation, so Koha refuses the reader's second title with tooManyReserves.
        AssertError(await PlaceAsync(host, reader.Id, secondTitle.Id), "reservations.limit_reached");

        // Rule 7: a third patron's queued reservation is cancelled once; a second cancellation finds nothing.
        var thirdPlaced = await PlaceAsync(host, third.Id, title.Id);
        Assert.True(thirdPlaced.IsSuccess, $"Expected the third patron's reservation, got {thirdPlaced.Error?.Definition.Code}.");
        Assert.False(thirdPlaced.Value.CopyOnShelf);
        AssertError(await CancelAsync(host, other.Id, thirdPlaced.Value.Id), "reservations.not_found");
        var cancelled = await CancelAsync(host, third.Id, thirdPlaced.Value.Id);
        Assert.True(cancelled.IsSuccess, $"Expected the cancellation, got {cancelled.Error?.Definition.Code}.");
        AssertError(await CancelAsync(host, third.Id, thirdPlaced.Value.Id), "reservations.not_found");

        // A return sets the second title's book aside for the other patron with the patron type's pickup days.
        var returned = await host.Resolve<ReturnBookUseCase>()
            .ExecuteAsync(new ReturnBookRequest(secondCopy.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.True(returned.Value.Reservation?.SetAside, "Koha did not set the returned book aside.");
        var returnedRow = await FindReadyAsync(host, otherPlaced.Value.Id);
        Assert.Equal((secondTitle.Id, secondTitle.Name, secondCopy.Barcode), (returnedRow.TitleId, returnedRow.Title, returnedRow.Barcode));
        Assert.Equal((other.Id.ToString(CultureInfo.InvariantCulture), other.CardNumber, $"Reserve {other.Surname}"), (returnedRow.Patron?.Id, returnedRow.Patron?.CardNumber, returnedRow.Patron?.Name));
        Assert.NotNull(returnedRow.ReadySince);
        Assert.Equal(returnedRow.ReadySince.Value.AddDays(PickupDays), returnedRow.LastDay);

        // The check-outs of the set-aside books to their patrons fill both reservations.
        await FillAsync(host, returns, reader, shelfCopy);
        await FillAsync(host, returns, other, secondCopy);
        Assert.Empty(await ListAsync(host, reader.Id));
        Assert.Empty(await ListAsync(host, other.Id));
    }

    /// <summary>
    /// Brief 045, rule 6: with two copies on the shelf and one reservation in the queue by patron B, patron A checks out
    /// the first copy without "check out anyway", and B's reservation stays first in the queue; patron C is then refused
    /// the second copy as reserved, because it is the last copy that B needs.
    /// </summary>
    [Fact]
    public async Task Rule_045_6_a_spare_copy_is_checked_out_without_a_question_and_the_last_one_stays_reserved()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TitleHolds(client);

        await PreparePatronTypeAsync(host, client);
        var walkIn = await CreatePatronAsync(client, patrons);
        var reader = await CreatePatronAsync(client, patrons);
        var late = await CreatePatronAsync(client, patrons);
        var title = await CreateTitleAsync(titles, holds, copies: 2);
        var placed = await PlaceAsync(host, reader.Id, title.Id);
        Assert.True(placed.IsSuccess, $"Expected the reservation, got {placed.Error?.Definition.Code}.");

        returns.CheckedOut(title.Copies[0].ItemId);
        var first = await CheckOutBookAsync(host, walkIn.Id, title.Copies[0].Barcode);
        Assert.True(first.IsSuccess, $"Expected the check-out of the spare copy, got {first.Error?.Definition.Code}.");
        var queued = Assert.Single(await ListAsync(host, reader.Id));
        Assert.Equal((placed.Value.Id, "queued", (int?)1), (queued.Id, queued.State, queued.QueuePosition));

        returns.CheckedOut(title.Copies[1].ItemId);
        AssertError(await CheckOutBookAsync(host, late.Id, title.Copies[1].Barcode), "loans.reserved");
        Assert.Single(await ListAsync(host, reader.Id));
    }

    /// <summary>
    /// Koha answers with <c>effective_not_for_loan_status</c> in the list of a title's copies and in the search by
    /// barcode, and gives it the copy's own status when that is not 0. The test Koha has no item type that is not for
    /// loan, so this check does not show the status that comes from an item type.
    /// </summary>
    [Fact]
    public async Task Rule_023_3_a_title_whose_only_copy_is_not_for_loan_has_no_copies_and_the_copy_cannot_be_set_aside()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var holds = new TitleHolds(client);

        await PreparePatronTypeAsync(host, client);
        var reader = await CreatePatronAsync(client, patrons);
        var title = await CreateTitleAsync(titles, holds, copies: 1);
        var lendable = await PlaceAsync(host, reader.Id, title.Id);
        Assert.True(lendable.IsSuccess, $"Expected the reservation, got {lendable.Error?.Definition.Code}.");

        await ChangeItemAsync(client, title.Id, title.Copies[0].ItemId, new
        {
            not_for_loan_status = 1
        });

        Assert.Equal(1, (await RawItemAsync(client, title.Copies[0].ItemId)).GetProperty("effective_not_for_loan_status").GetInt32());
        AssertError(await PlaceAsync(host, reader.Id, title.Id), "reservations.no_copies");
        AssertError(await SetAsideAsync(host, title.Copies[0].Barcode), "reservations.cannot_set_aside");
    }

    /// <summary>
    /// Rule 4 of brief 023 and the hold count of brief 039 read only the holds of the title itself. Koha matches
    /// <c>biblio_id</c> as "contains" unless the request sends <c>_match=exact</c>. The check reserves a title and reads
    /// the holds of the title whose number is the reserved title's number without its last digit: Koha returns the
    /// reservation for that shorter number without <c>_match=exact</c>, and with it neither Koha nor either adapter does.
    /// </summary>
    [Fact]
    public async Task Rules_023_4_and_039_read_only_the_holds_of_the_title_itself()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TitleHolds(client);

        await PreparePatronTypeAsync(host, client);
        var borrower = await CreatePatronAsync(client, patrons);
        var reader = await CreatePatronAsync(client, patrons);
        var title = await CreateTitleAsync(titles, holds, copies: 1);
        await CheckOutAsync(client, returns, title.Copies[0].ItemId, borrower.Id);
        var placed = await PlaceAsync(host, reader.Id, title.Id);
        Assert.True(placed.IsSuccess, $"Expected the reservation, got {placed.Error?.Definition.Code}.");
        var holdId = int.Parse(placed.Value.Id, CultureInfo.InvariantCulture);

        Assert.True(title.Id.Length >= 2, $"Title {title.Id} has no shorter number that its number contains.");
        Assert.True(TitleId.TryCreate(title.Id[..^1], out var shorter));
        Assert.True(TitleId.TryCreate(title.Id, out var reserved));

        // Koha's own behavior: without _match=exact, the shorter number finds the reservation; with it, it does not.
        Assert.Contains(holdId, await HoldIdsAsync(client, $"holds?biblio_id={shorter}&_per_page=-1"));
        var exact = await HoldIdsAsync(client, $"holds?biblio_id={shorter}&_match=exact&_per_page=-1");
        Assert.DoesNotContain(holdId, exact);

        // Rule 4 of brief 023: the shorter number's holds do not hold the reservation; the reserved title's do.
        var reservations = host.Resolve<ITitleShelfGateway>();
        var shorterReservations = await reservations.ListTitleReservationsAsync(shorter, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.DoesNotContain(shorterReservations, reservation => reservation.Id.Value == holdId);
        Assert.All(shorterReservations, reservation => Assert.Equal(shorter.Value, reservation.TitleId));
        var ownReservation = Assert.Single(await reservations.ListTitleReservationsAsync(reserved, Cancellation).WaitAsync(CheckLimit, Cancellation));
        Assert.Equal(holdId, ownReservation.Id.Value);

        // Brief 039: the shorter number's hold count is that of its exact holds; the reserved title has one hold.
        var lostLoans = host.Resolve<ILostLoanGateway>();
        Assert.Equal(exact.Count, (await lostLoans.ListTitleHoldsAsync(shorter, Cancellation).WaitAsync(CheckLimit, Cancellation)).Count);
        Assert.Single(await lostLoans.ListTitleHoldsAsync(reserved, Cancellation).WaitAsync(CheckLimit, Cancellation));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The <c>hold_id</c> of each hold that <c>listHolds</c> from the official contract returns for the query.</summary>
    private static async Task<IReadOnlyList<int>> HoldIdsAsync(HttpClient client, string pathAndQuery)
    {
        using var response = await client.GetAsync(pathAndQuery, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray().Select(hold => hold.GetProperty("hold_id").GetInt32())];
    }

    /// <summary>The number of <c>POST /holds</c> and <c>DELETE /holds/{hold_id}</c> that the application sent.</summary>
    private static int HoldWrites(TestKohaHost host) =>
        host.Api.Exchanges.Count(exchange =>
            (exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/holds", StringComparison.Ordinal))
            || (exchange.Method == HttpMethod.Delete && exchange.Uri.AbsolutePath.Contains("/holds/", StringComparison.Ordinal)));

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, string code)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && result.Error.Definition.Code == code,
            $"Expected {code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    /// <summary>The number of <c>POST /checkins</c> that the application sent.</summary>
    private static int CheckIns(TestKohaHost host) =>
        host.Api.Exchanges.Count(exchange => exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/checkins", StringComparison.Ordinal));

    private static Task<ApplicationResult<SetAsideCopyResponse>> SetAsideAsync(TestKohaHost host, string barcode) =>
        host.Resolve<SetAsideCopyUseCase>()
            .ExecuteAsync(new SetAsideCopyRequest(barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<LoanResponse>> CheckOutBookAsync(TestKohaHost host, int patronId, string barcode) =>
        host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patronId.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>Checks the set-aside copy out to its patron with the application, which fills the reservation.</summary>
    private static async Task FillAsync(
        TestKohaHost host,
        TestKohaReturns returns,
        (int Id, string Surname, string? CardNumber) patron,
        (int ItemId, string Barcode) copy)
    {
        returns.CheckedOut(copy.ItemId);
        var checkedOut = await CheckOutBookAsync(host, patron.Id, copy.Barcode);
        Assert.True(checkedOut.IsSuccess, $"Expected the check-out, got {checkedOut.Error?.Definition.Code}.");
    }

    /// <summary>
    /// Reads the reserved titles with a copy on the shelf page by page, and returns the title's row, or <c>null</c> when
    /// the title has none.
    /// </summary>
    private static async Task<ReservationToFetchResponse?> FindToFetchAsync(TestKohaHost host, string titleId)
    {
        for (var page = 1; ; page++)
        {
            var result = await host.Resolve<ListReservationsToFetchUseCase>()
                .ExecuteAsync(new ListReservationsToFetchRequest(page.ToString(CultureInfo.InvariantCulture), "100"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation);
            Assert.True(result.IsSuccess, $"Expected the titles to fetch, got {result.Error?.Definition.Code}.");
            if (result.Value.Titles.FirstOrDefault(row => row.TitleId == titleId) is { } row)
            {
                return row;
            }

            if (page * 100 >= result.Value.Total)
            {
                return null;
            }
        }
    }

    /// <summary>The title's holds as <c>listHolds</c> from the official contract returns them, matched exactly.</summary>
    private static async Task<IReadOnlyList<JsonElement>> RawHoldsAsync(HttpClient client, string titleId)
    {
        using var response = await client.GetAsync($"holds?biblio_id={titleId}&_match=exact&_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray()];
    }

    /// <summary>The item as <c>getItem</c> from the official contract returns it.</summary>
    private static async Task<JsonElement> RawItemAsync(HttpClient client, int itemId)
    {
        using var response = await client.GetAsync($"items/{itemId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    /// <summary>Changes the item with <c>updateBiblioItem</c> from the official contract, without the application.</summary>
    private static async Task ChangeItemAsync(HttpClient client, string titleId, int itemId, object change)
    {
        using var response = await client.PutAsJsonAsync($"biblios/{titleId}/items/{itemId}", change, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<ApplicationResult<PlacedReservationResponse>> PlaceAsync(TestKohaHost host, int patronId, string titleId) =>
        host.Resolve<PlaceReservationUseCase>()
            .ExecuteAsync(new PlaceReservationRequest(patronId.ToString(CultureInfo.InvariantCulture), titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<ReservationCancelledResponse>> CancelAsync(TestKohaHost host, int patronId, string reservationId) =>
        host.Resolve<CancelReservationUseCase>()
            .ExecuteAsync(new CancelReservationRequest(patronId.ToString(CultureInfo.InvariantCulture), reservationId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<IReadOnlyList<PatronReservationResponse>> ListAsync(TestKohaHost host, int patronId)
    {
        var result = await host.Resolve<ListPatronReservationsUseCase>()
            .ExecuteAsync(new ListPatronReservationsRequest(patronId.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the reservations, got {result.Error?.Definition.Code}.");
        return result.Value.Reservations;
    }

    /// <summary>Reads the books ready for pickup page by page until the reservation's row is found.</summary>
    private static async Task<ReadyReservationResponse> FindReadyAsync(TestKohaHost host, string reservationId)
    {
        for (var page = 1; ; page++)
        {
            var result = await host.Resolve<ListReadyReservationsUseCase>()
                .ExecuteAsync(new ListReadyReservationsRequest(page.ToString(CultureInfo.InvariantCulture), "100"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation);
            Assert.True(result.IsSuccess, $"Expected the books ready for pickup, got {result.Error?.Definition.Code}.");
            if (result.Value.Reservations.FirstOrDefault(row => row.Id == reservationId) is { } row)
            {
                return row;
            }

            Assert.True(page * 100 < result.Value.Total, $"Reservation {reservationId} is not among the {result.Value.Total} books ready for pickup.");
        }
    }

    /// <summary>
    /// Makes sure that the test Koha has <see cref="Category"/>, and lets its patrons borrow and reserve one title. The
    /// check of brief 055, rule 1, uses it too.
    /// </summary>
    internal static async Task PreparePatronTypeAsync(TestKohaHost host, HttpClient client)
    {
        await EnsureCategoryAsync(client);
        var limits = await host.Resolve<SetPatronTypeLimitsUseCase>()
            .ExecuteAsync(new SetPatronTypeLimitsRequest(Category, 5, 14, 1, 14, 0, 1, PickupDays), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(limits.IsSuccess, $"Expected the limits, got {limits.Error?.Definition.Code}.");
    }

    /// <summary>
    /// Creates <see cref="Category"/> with <c>addPatronCategory</c> from the official contract when the test Koha lacks
    /// it. Koha's REST API cannot delete it again, so it stays for the next run.
    /// </summary>
    private static async Task EnsureCategoryAsync(HttpClient client)
    {
        using (var existing = await client.GetAsync("patron_categories?_per_page=-1", Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, existing.StatusCode);
            var categories = await existing.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            if (categories.EnumerateArray().Any(category => category.GetProperty("patron_category_id").GetString() == Category))
            {
                return;
            }
        }

        using var created = await client.PostAsJsonAsync(
            "patron_categories",
            new
            {
                patron_category_id = Category,
                name = "Reservation check (brief 023)",
                enrolment_period = 12,
                enrolment_fee = 0,
                category_type = "A",
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    /// <summary>Creates a patron of <see cref="Category"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    internal static async Task<(int Id, string Surname, string? CardNumber)> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var surname = $"MORESERVE{TestKohaPatrons.Unique()}";
        var body = new
        {
            firstname = "Reserve",
            surname,
            category_id = Category,
            library_id = TestKohaHost.LibraryId,
            expiry_date = "2099-12-31",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patron = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var patronId = patron.GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return (patronId, surname, patron.GetProperty("cardnumber").GetString());
    }

    /// <summary>
    /// Creates a title with its copies, without the application, and records it for the clean-up. The check of brief 038,
    /// rule 7, uses it too.
    /// </summary>
    internal static async Task<(string Id, string Name, IReadOnlyList<(int ItemId, string Barcode)> Copies)> CreateTitleAsync(
        TestKohaTitles titles,
        TitleHolds holds,
        int copies)
    {
        var name = $"Minioasis reservation check {TestKohaPatrons.Unique()}";
        var titleId = await titles.CreateRecordAsync($$$"""[{"245":{"ind1":"1","ind2":"0","subfields":[{"a":"{{{name}}}"}]}}]""");
        holds.Created(titleId);
        for (var copy = 0; copy < copies; copy++)
        {
            await titles.CreateItemAsync(titleId, "TEST");
        }

        var items = await titles.ItemsAsync(titleId);
        return (titleId, name, [.. items.Select(item => (item.GetProperty("item_id").GetInt32(), item.GetProperty("external_id").GetString()!))]);
    }

    /// <summary>Checks out the item with <c>addCheckout</c> from the official contract, without the application.</summary>
    internal static async Task CheckOutAsync(HttpClient client, TestKohaReturns returns, int itemId, int patronId)
    {
        returns.CheckedOut(itemId);
        using var response = await client.PostAsJsonAsync("checkouts", new
        {
            item_id = itemId,
            patron_id = patronId
        }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// Deletes every current reservation of the recorded titles, with <c>listHolds</c> and <c>deleteHold</c> from the
    /// official contract, before the copies are returned and deleted: Koha refuses to delete a copy that is set aside.
    /// The list is read with <c>_match=exact</c>, so that the clean-up never deletes a reservation of another title
    /// whose number contains the recorded one.
    /// </summary>
    internal sealed class TitleHolds(HttpClient client) : IAsyncDisposable
    {
        private readonly List<string> titles = [];

        public void Created(string titleId) => titles.Add(titleId);

        public async ValueTask DisposeAsync()
        {
            foreach (var titleId in titles)
            {
                using var response = await client.GetAsync($"holds?biblio_id={titleId}&_match=exact&_per_page=-1", CancellationToken.None);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    continue;
                }

                foreach (var hold in (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None)).EnumerateArray())
                {
                    using var deleted = await client.DeleteAsync($"holds/{hold.GetProperty("hold_id").GetInt32()}", CancellationToken.None);
                }
            }
        }
    }
}
