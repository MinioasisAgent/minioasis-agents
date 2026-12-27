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
        string? lastDay = null,
        int titleId = 977,
        bool suspended = false) =>
        new(
            Id(id),
            Patron(patronId),
            TitleId: titleId,
            Title: "The Little Prince",
            DateOnly.Parse(reservedOn, CultureInfo.InvariantCulture),
            status,
            priority,
            itemId,
            barcode,
            lastDay is null ? null : DateOnly.Parse(lastDay, CultureInfo.InvariantCulture),
            suspended);

    /// <summary>A copy whose barcode is "MO-" and its item number, unless <paramref name="barcode"/> is given.</summary>
    public static TitleCopy Copy(
        int itemId,
        int lost = 0,
        int withdrawn = 0,
        int notForLoan = 0,
        bool checkedOut = true,
        string? barcode = "") =>
        new(Item(itemId), lost, withdrawn, notForLoan, checkedOut, barcode == "" ? $"MO-{itemId}" : barcode);

    public static ReservationId Id(int value) =>
        ReservationId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    public static PatronId Patron(int value) =>
        PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static ItemId Item(int value) =>
        ItemId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));
}
