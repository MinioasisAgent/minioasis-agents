using Minioasis.Application.Items.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Reservations.TestDoubles;

internal static class ReservationRecords
{
    public static StoredReservation Reservation(
        int id,
        int patronId = 42,
        string? status = null,
        int priority = 1,
        int? itemId = null,
        string reservedOn = "2026-12-10",
        string? barcode = null,
        string? lastDay = null) =>
        new(
            Id(id),
            Patron(patronId),
            TitleId: 977,
            Title: "The Little Prince",
            DateOnly.Parse(reservedOn, CultureInfo.InvariantCulture),
            status,
            priority,
            itemId,
            barcode,
            lastDay is null ? null : DateOnly.Parse(lastDay, CultureInfo.InvariantCulture));

    public static TitleCopy Copy(int itemId, int lost = 0, int withdrawn = 0, int notForLoan = 0, bool checkedOut = true) =>
        new(Item(itemId), lost, withdrawn, notForLoan, checkedOut);

    public static ReservationId Id(int value) =>
        ReservationId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    public static PatronId Patron(int value) =>
        PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static ItemId Item(int value) =>
        ItemId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
