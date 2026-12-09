using Minioasis.Application.Members.Models;
using Minioasis.Application.Returns.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

/// <summary>Returns and patrons as the gateways give them.</summary>
internal static class ReturnRecords
{
    public static ReturnPatron Patron(int id = 42, string? cardNumber = "1043", string? firstName = "Mei Ling", string? lastName = "Tan") =>
        new(MemberId.TryCreate(id, out var memberId) ? memberId : throw new ArgumentOutOfRangeException(nameof(id)), cardNumber, firstName, lastName);

    public static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    public static ReturnedBook Book(ReturnPatron? member = null, FoundReservation? reservation = null) =>
        new(12, "30001", "The Little Prince", At("2026-12-08T10:15:00+08:00"), At("2026-12-20T23:59:00+08:00"), member, reservation);

    public static ReturnedLoan Loan(string barcode, ReturnPatron? member = null) =>
        new(12, barcode, "The Little Prince", At("2026-12-08T10:15:00+08:00"), At("2026-12-20T23:59:00+08:00"), member);
}
