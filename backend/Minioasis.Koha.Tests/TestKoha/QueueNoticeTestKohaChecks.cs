using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 038, rule 7, against the test Koha (TS-013): Koha renumbers a title's queue when a reservation is
/// cancelled, when a check-in sets a book aside, and when a check-out fills the borrower's own reservation, and "check
/// out anyway" puts the reservation of the set-aside book back as number 1 and moves the others down. After each action,
/// the check reads the title's reservations as the bot does, and compares the patrons that the action's queue notice
/// names with the patrons whose place Koha changed.
/// </summary>
/// <remarks>
/// The check uses the patron type of <see cref="ReservationTestKohaChecks"/>, which allows one reservation for each
/// patron, and runs in that check's collection. It creates its own patrons, titles, and copies, and deletes them all.
/// It skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class QueueNoticeTestKohaChecks
{
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rule_038_7_the_queue_notices_name_exactly_the_patrons_whose_place_Koha_changed()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new ReservationTestKohaChecks.TitleHolds(client);
        await ReservationTestKohaChecks.PreparePatronTypeAsync(host, client);

        var borrower = await PatronAsync(client, patrons);
        var (b, c, d, e, f) = (
            await PatronAsync(client, patrons),
            await PatronAsync(client, patrons),
            await PatronAsync(client, patrons),
            await PatronAsync(client, patrons),
            await PatronAsync(client, patrons));
        var title = await ReservationTestKohaChecks.CreateTitleAsync(titles, holds, copies: 1);
        var copy = title.Copies[0];
        await ReservationTestKohaChecks.CheckOutAsync(client, returns, copy.ItemId, borrower);
        foreach (var patron in new[] { b, c, d, e })
        {
            await PlaceAsync(host, patron, title.Id);
        }

        Assert.Equal([(b, 1), (c, 2), (d, 3), (e, 4)], Queue(await ReadAsync(host, title.Id)));

        // A cancellation: the patrons behind the cancelled reservation move up, and the queue notice names them.
        var reservationOfC = (await ReadAsync(host, title.Id)).Single(reservation => reservation.PatronId == Id(c)).Id;
        var notices = new RecordingNotices();
        var cancelled = await host.Create<CancelReservationUseCase>(notices)
            .ExecuteAsync(new CancelReservationRequest(Id(c), reservationOfC), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(cancelled.IsSuccess, $"Expected the cancellation, got {cancelled.Error?.Definition.Code}.");
        var after = await ReadAsync(host, title.Id);
        Assert.Equal([(b, 1), (d, 2), (e, 3)], Queue(after));
        Assert.Equal([(d, 2), (e, 3)], Named(notices, after));

        // A check-in sets the book aside for b: everyone in the queue moves up.
        notices = new RecordingNotices();
        var returned = await host.Create<ReturnBookUseCase>(notices)
            .ExecuteAsync(new ReturnBookRequest(copy.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        Assert.True(returned.Value.Reservation?.SetAside, "Koha did not set the returned book aside.");
        after = await ReadAsync(host, title.Id);
        Assert.Equal([(d, 1), (e, 2)], Queue(after));
        Assert.Equal("readyForPickup", after.Single(reservation => reservation.PatronId == Id(b)).State);
        Assert.Contains(notices.Sent, notice => notice is PatronNotice.ReadyForCollection ready && ready.PatronId.Value == b);
        Assert.Equal([(d, 1), (e, 2)], Named(notices, after));

        // "Check out anyway" by e, number 2, of the book set aside for b: b is put back as number 1, which moves d down
        // to 2 and e to 3, and the loan then fills e's own reservation, which moves f back up to 3. Only d has a new place.
        await PlaceAsync(host, f, title.Id);
        Assert.Equal([(d, 1), (e, 2), (f, 3)], Queue(await ReadAsync(host, title.Id)));
        notices = new RecordingNotices();
        returns.CheckedOut(copy.ItemId);
        var anyway = await CheckOutAsync(host, notices, e, copy.Barcode, anyway: true);
        Assert.True(anyway.IsSuccess, $"Expected the check-out, got {anyway.Error?.Definition.Code}.");
        after = await ReadAsync(host, title.Id);
        Assert.Equal([(b, 1), (d, 2), (f, 3)], Queue(after));
        Assert.Contains(notices.Sent, notice => notice is PatronNotice.NoLongerReady);
        Assert.Equal([(d, 2)], Named(notices, after));

        // A check-out that fills the borrower's own reservation, first in the queue, of a second title whose copy is on
        // the shelf: everyone behind moves up.
        var (g, h, i) = (await PatronAsync(client, patrons), await PatronAsync(client, patrons), await PatronAsync(client, patrons));
        var second = await ReservationTestKohaChecks.CreateTitleAsync(titles, holds, copies: 1);
        foreach (var patron in new[] { g, h, i })
        {
            await PlaceAsync(host, patron, second.Id);
        }

        notices = new RecordingNotices();
        returns.CheckedOut(second.Copies[0].ItemId);
        var filled = await CheckOutAsync(host, notices, g, second.Copies[0].Barcode, anyway: false);
        Assert.True(filled.IsSuccess, $"Expected the check-out, got {filled.Error?.Definition.Code}.");
        after = await ReadAsync(host, second.Id);
        Assert.Equal([(h, 1), (i, 2)], Queue(after));
        Assert.Equal([(h, 1), (i, 2)], Named(notices, after));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Id(int patronId) => patronId.ToString(CultureInfo.InvariantCulture);

    private static async Task<int> PatronAsync(HttpClient client, TestKohaPatrons patrons) =>
        (await ReservationTestKohaChecks.CreatePatronAsync(client, patrons)).Id;

    private static async Task PlaceAsync(TestKohaHost host, int patronId, string titleId)
    {
        var placed = await host.Resolve<PlaceReservationUseCase>()
            .ExecuteAsync(new PlaceReservationRequest(Id(patronId), titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(placed.IsSuccess, $"Expected the reservation, got {placed.Error?.Definition.Code}.");
    }

    private static Task<ApplicationResult<LoanResponse>> CheckOutAsync(
        TestKohaHost host,
        RecordingNotices notices,
        int patronId,
        string barcode,
        bool anyway) =>
        host.Create<CheckOutBookUseCase>(notices)
            .ExecuteAsync(new CheckOutBookRequest(Id(patronId), barcode, anyway), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>The title's reservations as the bot reads them after an action.</summary>
    private static async Task<IReadOnlyList<TitleReservationResponse>> ReadAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<ListTitleReservationsUseCase>()
            .ExecuteAsync(new ListTitleReservationsRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title's reservations, got {result.Error?.Definition.Code}.");
        return result.Value.Reservations;
    }

    /// <summary>The queued reservations, as patron and place, in the order of their places.</summary>
    private static List<(int Patron, int? Place)> Queue(IEnumerable<TitleReservationResponse> reservations) =>
        [.. reservations
            .Where(reservation => reservation.State == "queued")
            .OrderBy(reservation => reservation.QueuePosition)
            .Select(reservation => (int.Parse(reservation.PatronId, CultureInfo.InvariantCulture), reservation.QueuePosition))];

    /// <summary>The patrons and places that the action's one queue notice names, read against the title's reservations.</summary>
    private static List<(int Patron, int? Place)> Named(RecordingNotices notices, IReadOnlyList<TitleReservationResponse> after) =>
        Queue(Assert.Single(notices.Sent.OfType<PatronNotice.QueueMoved>()).Moved(after));

    /// <summary>Records the notices that a use case sends, in place of the bot.</summary>
    private sealed class RecordingNotices : IPatronNoticeGateway
    {
        public List<PatronNotice> Sent { get; } = [];

        public void Send(IReadOnlyList<PatronNotice> notices) => Sent.AddRange(notices);
    }
}
