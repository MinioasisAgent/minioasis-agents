using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

/// <summary>
/// Brief 045, rule 6: without "check out anyway", a copy that Koha refuses only because of a reservation in the queue is
/// checked out when enough other copies stay on the shelf. The copy is item 232 of title 1232, and the patron is 42.
/// </summary>
public sealed class SpareCopyCheckOutTests
{
    private const int Title = 1232;

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T16:21:47Z", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Rule_045_6_a_spare_copy_on_the_shelf_for_each_other_patron_in_the_queue_lets_the_copy_be_checked_out_with_kohas_confirmation()
    {
        var anyway = ReservedForAnother();
        var shelf = Shelf(
            [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false)],
            [ReservationRecords.Reservation(30, patronId: 7)]);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.True(result.IsSuccess);
        Assert.Equal(["find MO-0001", "availability 42 232", "check out 42 232 token-1"], anyway.Calls);
        Assert.Equal([$"copies {Title}", $"reservations {Title}"], shelf.Calls);
    }

    [Fact]
    public async Task Rule_045_6_fewer_spare_copies_than_other_patrons_in_the_queue_refuses_as_reserved_without_a_write()
    {
        var anyway = ReservedForAnother();
        var shelf = Shelf(
            [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false)],
            [ReservationRecords.Reservation(30, patronId: 7), ReservationRecords.Reservation(31, patronId: 8, priority: 2)]);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_the_last_copy_on_the_shelf_stays_for_the_patron_who_waits()
    {
        var anyway = ReservedForAnother();
        var shelf = Shelf([ReservationRecords.Copy(232, checkedOut: false)], [ReservationRecords.Reservation(30, patronId: 7)]);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_a_reservation_in_the_queue_that_names_this_copy_refuses_as_reserved_whatever_the_spare_copies()
    {
        var anyway = ReservedForAnother();
        var shelf = Shelf(
            [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false), ReservationRecords.Copy(234, checkedOut: false)],
            [ReservationRecords.Reservation(30, patronId: 7, itemId: 232)]);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_counts_only_other_patrons_reservations_in_the_queue_and_only_copies_on_the_shelf()
    {
        // Waiting: patron 7 only. Patron 42's own reservation, patron 8's suspended one, and patron 9's ready one do not
        // count. Spare: 236 only, because 233 is on loan, 234 is lost, and 235 is set aside for patron 9.
        var anyway = ReservedForAnother();
        var shelf = Shelf(
            [
                ReservationRecords.Copy(232, checkedOut: false),
                ReservationRecords.Copy(233, checkedOut: true),
                ReservationRecords.Copy(234, lost: 1, checkedOut: false),
                ReservationRecords.Copy(235, checkedOut: false),
                ReservationRecords.Copy(236, checkedOut: false),
            ],
            [
                ReservationRecords.Reservation(30, patronId: 7),
                ReservationRecords.Reservation(31, patronId: 42, priority: 2),
                ReservationRecords.Reservation(32, patronId: 8, priority: 3, suspended: true),
                ReservationRecords.Reservation(33, patronId: 9, status: "W", itemId: 235),
            ]);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.True(result.IsSuccess);
        Assert.Contains("check out 42 232 token-1", anyway.Calls);
    }

    [Theory]
    [InlineData("on loan")]
    [InlineData("lost")]
    [InlineData("withdrawn")]
    [InlineData("not for loan")]
    [InlineData("set aside")]
    public async Task Rule_045_6_another_copy_that_is_not_on_the_shelf_is_no_spare_copy(string otherCopy)
    {
        // Patron 7 waits in the queue, and the title's only other copy, 233, is not on the shelf (brief 023, rule 10).
        TitleCopy[] copies = otherCopy switch
        {
            "on loan" => [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: true)],
            "lost" => [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, lost: 1, checkedOut: false)],
            "withdrawn" => [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, withdrawn: 1, checkedOut: false)],
            "not for loan" => [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, notForLoan: 1, checkedOut: false)],
            _ => [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false)],
        };
        StoredReservation[] reservations = otherCopy == "set aside"
            ? [ReservationRecords.Reservation(30, patronId: 7), ReservationRecords.Reservation(33, patronId: 9, status: "W", itemId: 233)]
            : [ReservationRecords.Reservation(30, patronId: 7)];
        var anyway = ReservedForAnother();
        var shelf = Shelf(copies, reservations);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.Equal([$"copies {Title}", $"reservations {Title}"], shelf.Calls);
        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_any_other_reason_in_kohas_availability_keeps_the_refusal_and_reads_no_shelf()
    {
        var anyway = new FakeCheckOutAnywayGateway(
            CheckOutAvailabilityGatewayResult.Blocked(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.NotForLoan)));
        var shelf = Shelf([ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false)], []);

        var result = await ExecuteAsync(anyway, shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.Empty(shelf.Calls);
    }

    [Fact]
    public async Task Rule_045_6_a_failure_of_koha_in_a_read_of_the_shelf_checks_nothing_out()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var anyway = ReservedForAnother();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(anyway, new FakeTitleShelfGateway { Failure = failure }));

        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_045_6_a_failure_of_koha_in_the_read_of_the_reservations_after_the_copies_checks_nothing_out()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var anyway = ReservedForAnother();
        var shelf = new FakeTitleShelfGateway { ReservationsFailure = failure };
        shelf.Copies[Title] = new TitleCopies(
            "The Little Prince",
            [ReservationRecords.Copy(232, checkedOut: false), ReservationRecords.Copy(233, checkedOut: false)]);

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(anyway, shelf));

        Assert.Equal([$"copies {Title}", $"reservations {Title}"], shelf.Calls);
        Assert.DoesNotContain(anyway.Calls, call => call.StartsWith("check out", StringComparison.Ordinal));
    }

    private static FakeCheckOutAnywayGateway ReservedForAnother() =>
        new(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-1"));

    private static FakeTitleShelfGateway Shelf(TitleCopy[] copies, StoredReservation[] reservations)
    {
        var shelf = new FakeTitleShelfGateway();
        shelf.Copies[Title] = new TitleCopies("The Little Prince", copies);
        shelf.Reservations[Title] = [.. reservations.Select(reservation => reservation with { TitleId = Title })];
        return shelf;
    }

    private static Task<ApplicationResult<LoanResponse>> ExecuteAsync(FakeCheckOutAnywayGateway anyway, FakeTitleShelfGateway shelf) =>
        new CheckOutBookUseCase(
                new FakeGetPatronGateway(LoanRecords.Patron()),
                PatronStandings.Of(),
                new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved)),
                anyway,
                shelf,
                new FakeListPatronReservationsGateway([]),
                new RecordingPatronNoticeGateway(),
                LostBookCharges.Of(),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new CheckOutBookRequest("42", "MO-0001"), TestContext.Current.CancellationToken);
}
