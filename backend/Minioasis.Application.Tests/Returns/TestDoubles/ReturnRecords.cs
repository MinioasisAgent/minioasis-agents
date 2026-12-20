using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

/// <summary>Returns and patrons as the gateways give them.</summary>
internal static class ReturnRecords
{
    public static ReturnPatron Patron(int id = 42, string? cardNumber = "1043", string? firstName = "Mei Ling", string? lastName = "Tan") =>
        new(PatronId.TryCreate(id, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(id)), cardNumber, firstName, lastName);

    public static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    public static ReturnedBook Book(
        ReturnPatron? patron = null,
        FoundReservation? reservation = null,
        string returnedAt = "2026-12-08T10:15:00+08:00",
        string dueAt = "2026-12-20T23:59:00+08:00",
        bool damaged = false) =>
        new(12, "30001", "The Little Prince", At(returnedAt), At(dueAt), patron, reservation, damaged);

    public static ReturnedLoan Loan(
        string barcode,
        ReturnPatron? patron = null,
        string returnedAt = "2026-12-08T10:15:00+08:00",
        string dueAt = "2026-12-20T23:59:00+08:00") =>
        new(12, barcode, "The Little Prince", At(returnedAt), At(dueAt), patron);
}
