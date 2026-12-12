using Minioasis.Application.Patrons.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The seven limits of a patron type, each valid by the field rules of brief 004, part 3, and brief 023, part 2,
/// step 10.
/// </summary>
public sealed record PatronTypeLimits
{
    private PatronTypeLimits(
        int bookLimit,
        int loanDays,
        int renewals,
        int renewalDays,
        decimal finePerDay,
        int reservationsAllowed,
        int pickupDays)
    {
        BookLimit = bookLimit;
        LoanDays = loanDays;
        Renewals = renewals;
        RenewalDays = renewalDays;
        FinePerDay = finePerDay;
        ReservationsAllowed = reservationsAllowed;
        PickupDays = pickupDays;
    }

    public int BookLimit
    {
        get;
    }

    public int LoanDays
    {
        get;
    }

    public int Renewals
    {
        get;
    }

    public int RenewalDays
    {
        get;
    }

    public decimal FinePerDay
    {
        get;
    }

    /// <summary>The number of reservations that a patron of the type may hold, Koha's rule <c>reservesallowed</c>.</summary>
    public int ReservationsAllowed
    {
        get;
    }

    /// <summary>The days that a book ready for pickup waits for the patron, Koha's rule <c>holds_pickup_period</c>.</summary>
    public int PickupDays
    {
        get;
    }

    /// <summary>
    /// Checks the body of a change of the limits, then the seven limits, in the order of the table of brief 004, part
    /// 3, followed by brief 023's two, and names the first that is not valid.
    /// </summary>
    public static bool TryCreate(
        SetPatronTypeLimitsRequest request,
        [NotNullWhen(true)] out PatronTypeLimits? limits,
        out PatronTypeField invalidField)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IsMalformed)
        {
            limits = null;
            invalidField = PatronTypeField.Body;
            return false;
        }

        return TryCreate(
            request.BookLimit,
            request.LoanDays,
            request.Renewals,
            request.RenewalDays,
            request.FinePerDay,
            request.ReservationsAllowed,
            request.PickupDays,
            out limits,
            out invalidField);
    }

    /// <summary>
    /// Checks the five limits in the order of the table of brief 004, part 3, then the reservations (0 to 99) and the
    /// pickup days (1 to 99) of brief 023, part 2, step 10, and names the first that is not valid.
    /// Each argument is the text of a JSON number, or null when the client sent none (see
    /// <see cref="Requests.SetPatronTypeLimitsRequest"/>).
    /// </summary>
    public static bool TryCreate(
        string? bookLimit,
        string? loanDays,
        string? renewals,
        string? renewalDays,
        string? finePerDay,
        string? reservationsAllowed,
        string? pickupDays,
        [NotNullWhen(true)] out PatronTypeLimits? limits,
        out PatronTypeField invalidField)
    {
        limits = null;
        if (!TryReadBookLimit(bookLimit, out var validBookLimit))
        {
            invalidField = PatronTypeField.BookLimit;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(loanDays, 1, 365, out var validLoanDays))
        {
            invalidField = PatronTypeField.LoanDays;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(renewals, 0, 99, out var validRenewals))
        {
            invalidField = PatronTypeField.Renewals;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(renewalDays, 1, 365, out var validRenewalDays))
        {
            invalidField = PatronTypeField.RenewalDays;
            return false;
        }

        if (!NumberLiteral.TryReadAmount(finePerDay, 0m, 999.99m, out var validFinePerDay))
        {
            invalidField = PatronTypeField.FinePerDay;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(reservationsAllowed, 0, 99, out var validReservationsAllowed))
        {
            invalidField = PatronTypeField.ReservationsAllowed;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(pickupDays, 1, 99, out var validPickupDays))
        {
            invalidField = PatronTypeField.PickupDays;
            return false;
        }

        invalidField = default;
        limits = new PatronTypeLimits(
            validBookLimit,
            validLoanDays,
            validRenewals,
            validRenewalDays,
            validFinePerDay,
            validReservationsAllowed,
            validPickupDays);
        return true;
    }

    /// <summary>
    /// The rule of the book limit alone, for <see cref="NewPatronType"/>, which checks the enrolment fee and the
    /// membership length between the book limit and the other limits.
    /// </summary>
    internal static bool TryReadBookLimit(string? bookLimit, out int value) =>
        NumberLiteral.TryReadWholeNumber(bookLimit, 1, 99, out value);
}
