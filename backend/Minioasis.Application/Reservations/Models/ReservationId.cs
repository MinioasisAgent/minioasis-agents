using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// The Koha number of a reservation (Koha's <c>hold_id</c>): a whole number from 1 to 2147483647 (brief 023, part 3).
/// </summary>
public sealed record ReservationId
{
    private ReservationId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>
    /// Accepts one or more ASCII digits without a leading zero, whose value fits in a 32-bit signed integer, as for
    /// the item number of <c>getItem</c> (brief 001). Whitespace, a sign, a decimal point, or any other character is
    /// refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out ReservationId? reservationId)
    {
        reservationId = !string.IsNullOrEmpty(text)
            && text[0] != '0'
            && text.All(char.IsAsciiDigit)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? new ReservationId(value)
                : null;
        return reservationId is not null;
    }

    /// <summary>Accepts a positive number, such as one that Koha returned.</summary>
    public static bool TryCreate(int value, [NotNullWhen(true)] out ReservationId? reservationId)
    {
        reservationId = value > 0 ? new ReservationId(value) : null;
        return reservationId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
