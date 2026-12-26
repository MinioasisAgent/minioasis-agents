using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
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
/// The check of brief 023 against the test Koha (TS-013), through the use cases, the adapters, and the application's
/// handlers, as Api resolves them: rule 4 with a copy on the shelf and with a second reservation, a reservation when
/// every copy is on loan, rule 6 for <c>tooManyReserves</c> with a patron type that allows one reservation, rule 7 for
/// another patron's reservation and for one that is ready for pickup, a return that makes the book ready for pickup
/// with the patron type's pickup days and its row in <c>listReadyReservations</c>, and a check-out of that book to its
/// patron, which fills the reservation. A second check shows that rule 4 and brief 039 read only the holds of the title
/// itself.
/// </summary>
/// <remarks>
/// Koha's REST API cannot delete a patron category (brief 004, part 4), so the check keeps the category
/// <see cref="Category"/> for itself: it creates the category when the test Koha lacks it, and sets only that
/// category's rules, through <c>setPatronTypeLimits</c>. It never changes the default rule or a system preference. It
/// creates its own patrons, titles, and copies, and the clean-up deletes the reservations, returns the copies, and
/// deletes the copies, the titles, and the patrons. It skips itself when the five MINIOASIS_TEST_KOHA_* variables are
/// absent.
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
    public async Task Rules_023_4_6_7_and_10_reserve_set_aside_list_and_fill_a_reservation()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TitleHolds(client);

        // Step 10: the patron type allows one reservation and sets the book aside for four days.
        await PreparePatronTypeAsync(host, client);
        var types = await host.Resolve<ListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        var type = Assert.Single(types.Value!, candidate => candidate.Id == Category);
        Assert.Equal((1, PickupDays), (type.ReservationsAllowed, type.PickupDays));

        var borrower = await CreatePatronAsync(client, patrons);
        var reader = await CreatePatronAsync(client, patrons);
        var other = await CreatePatronAsync(client, patrons);
        var title = await CreateTitleAsync(titles, holds, copies: 2);
        var firstCopy = title.Copies[0];
        var secondCopy = title.Copies[1];

        // Rule 4: while a copy is on the shelf, nothing is written.
        AssertError(await PlaceAsync(host, reader.Id, title.Id), "reservations.copy_on_shelf");
        await CheckOutAsync(client, returns, firstCopy.ItemId, borrower.Id);
        AssertError(await PlaceAsync(host, reader.Id, title.Id), "reservations.copy_on_shelf");
        Assert.Equal(0, HoldWrites(host));

        // Every copy on loan: the reservation is placed, first in the queue, with the title.
        await CheckOutAsync(client, returns, secondCopy.ItemId, borrower.Id);
        var placed = await PlaceAsync(host, reader.Id, title.Id);
        Assert.True(placed.IsSuccess, $"Expected the reservation, got {placed.Error?.Definition.Code}.");
        var reservation = placed.Value;
        Assert.Equal((title.Id, title.Name, "queued", (int?)1), (reservation.TitleId, reservation.Title, reservation.State, reservation.QueuePosition));

        // Rule 4: a second reservation of the same title is refused by Minioasis, without a write.
        AssertError(await PlaceAsync(host, reader.Id, title.Id), "reservations.already_reserved");
        Assert.Equal(1, HoldWrites(host));

        // Rule 6: the patron type allows one reservation, so Koha refuses another title with tooManyReserves.
        var secondTitle = await CreateTitleAsync(titles, holds, copies: 1);
        await CheckOutAsync(client, returns, secondTitle.Copies[0].ItemId, borrower.Id);
        AssertError(await PlaceAsync(host, reader.Id, secondTitle.Id), "reservations.limit_reached");

        // Rule 7: another patron cannot cancel the reader's reservation; nothing is written.
        var otherPlaced = await PlaceAsync(host, other.Id, title.Id);
        Assert.True(otherPlaced.IsSuccess, $"Expected the second patron's reservation, got {otherPlaced.Error?.Definition.Code}.");
        Assert.Equal(2, otherPlaced.Value.QueuePosition);
        AssertError(await CancelAsync(host, other.Id, reservation.Id), "reservations.not_found");
        Assert.Equal("queued", (await ListAsync(host, reader.Id)).Single().State);

        // A return sets the book aside for the reader with the patron type's pickup days.
        var returned = await host.Resolve<ReturnBookUseCase>()
            .ExecuteAsync(new ReturnBookRequest(firstCopy.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.True(returned.Value.Reservation?.SetAside, "Koha did not set the returned book aside.");
        var ready = Assert.Single(await ListAsync(host, reader.Id));
        Assert.Equal((reservation.Id, "readyForPickup", (int?)null, firstCopy.Barcode), (ready.Id, ready.State, ready.QueuePosition, ready.Barcode));

        // The book is in the list of books ready for pickup, with the reader to contact.
        var row = await FindReadyAsync(host, reservation.Id);
        Assert.Equal((title.Id, title.Name, firstCopy.Barcode), (row.TitleId, row.Title, row.Barcode));
        Assert.Equal((reader.Id.ToString(CultureInfo.InvariantCulture), reader.CardNumber, $"Reserve {reader.Surname}"), (row.Patron?.Id, row.Patron?.CardNumber, row.Patron?.Name));
        Assert.NotNull(row.ReadySince);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.InRange(row.ReadySince.Value, today.AddDays(-1), today.AddDays(1));
        Assert.Equal(row.ReadySince.Value.AddDays(PickupDays), row.LastDay);
        Assert.Equal(row.LastDay, ready.LastDay);

        // Rule 7: a reservation that is ready for pickup is not cancelled.
        var writesBefore = HoldWrites(host);
        AssertError(await CancelAsync(host, reader.Id, reservation.Id), "reservations.ready_for_pickup");
        Assert.Equal(writesBefore, HoldWrites(host));

        // The check-out of the book to the reader fills the reservation.
        var checkedOut = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(reader.Id.ToString(CultureInfo.InvariantCulture), firstCopy.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(checkedOut.IsSuccess, $"Expected the check-out, got {checkedOut.Error?.Definition.Code}.");
        Assert.Empty(await ListAsync(host, reader.Id));
        returns.CheckedOut(firstCopy.ItemId);

        // Rule 7: the other patron cancels a queued reservation once; a second cancellation finds nothing.
        var otherId = otherPlaced.Value.Id;
        var cancelled = await CancelAsync(host, other.Id, otherId);
        Assert.True(cancelled.IsSuccess, $"Expected the cancellation, got {cancelled.Error?.Definition.Code}.");
        Assert.Empty(await ListAsync(host, other.Id));
        AssertError(await CancelAsync(host, other.Id, otherId), "reservations.not_found");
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
        var reservations = host.Resolve<IPlaceReservationGateway>();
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

    private static Task<ApplicationResult<PatronReservationResponse>> PlaceAsync(TestKohaHost host, int patronId, string titleId) =>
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

    /// <summary>Creates a title with its copies, without the application, and records it for the clean-up.</summary>
    private static async Task<(string Id, string Name, IReadOnlyList<(int ItemId, string Barcode)> Copies)> CreateTitleAsync(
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
    private static async Task CheckOutAsync(HttpClient client, TestKohaReturns returns, int itemId, int patronId)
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
    private sealed class TitleHolds(HttpClient client) : IAsyncDisposable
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
