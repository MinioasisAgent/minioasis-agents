using Minioasis.Application.Notices.Models;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Notices.Models;

/// <summary>Which reservations of a title a change of its queue moved (brief 038, rule 7).</summary>
public sealed class PatronNoticeTests
{
    private static readonly TitleId Title = TitleId.TryCreate(977, out var titleId) ? titleId : throw new InvalidOperationException();

    [Fact]
    public void Rule_7_every_reservation_waiting_from_the_place_that_left_the_queue_has_moved()
    {
        var after = Reservations(Queued("1", 1), Queued("2", 2), Queued("3", 3), Ready("9"));

        var moved = new PatronNotice.QueueMoved(Title, null, FromPlace: 2, ToPlace: null).Moved(after);

        Assert.Equal(["2", "3"], moved.Select(reservation => reservation.PatronId));
    }

    [Fact]
    public void Rule_7_check_out_anyway_with_the_borrowers_reservation_filled_moved_only_the_places_up_to_the_borrowers_old_place()
    {
        var after = Reservations(Queued("9", 1), Queued("1", 2), Queued("2", 3), Queued("3", 4));

        var moved = new PatronNotice.QueueMoved(Title, null, FromPlace: 2, ToPlace: 3).Moved(after);

        Assert.Equal(["1", "2"], moved.Select(reservation => reservation.PatronId));
    }

    [Fact]
    public void Rule_7_after_a_check_in_the_first_reservation_that_is_not_suspended_and_every_one_behind_it_have_moved()
    {
        var after = Reservations(Queued("3", 3), Queued("1", 1, suspended: true), Queued("2", 2), Ready("9"));

        var moved = new PatronNotice.QueueMoved(Title, null, FromPlace: null, ToPlace: null).Moved(after);

        Assert.Equal(["2", "3"], moved.Select(reservation => reservation.PatronId));
    }

    [Fact]
    public void Rule_7_a_queue_with_only_suspended_reservations_after_a_check_in_moved_nobody()
    {
        var after = Reservations(Queued("1", 1, suspended: true));

        Assert.Empty(new PatronNotice.QueueMoved(Title, null, FromPlace: null, ToPlace: null).Moved(after));
    }

    private static List<TitleReservationResponse> Reservations(params TitleReservationResponse[] reservations) => [.. reservations];

    private static TitleReservationResponse Queued(string patronId, int place, bool suspended = false) =>
        new($"10{patronId}", patronId, ReservationStates.Queued, place, null, suspended);

    private static TitleReservationResponse Ready(string patronId) =>
        new($"10{patronId}", patronId, ReservationStates.ReadyForPickup, null, new DateOnly(2026, 12, 31), false);
}
