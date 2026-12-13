using Minioasis.Application.Patrons.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// A patron type to add: the name without the white space around it, the enrolment fee, the membership length, and
/// the seven limits, and the deposit, each valid by the field rules of brief 004, part 3, brief 023, part 2, step 10,
/// brief 028, rule 7, and brief 030, part 3.
/// </summary>
public sealed record NewPatronType
{
    /// <summary>The largest deposit that staff can enter (brief 030, step 1).</summary>
    private const int MaxDeposit = 99999;

    private NewPatronType(string name, decimal enrolmentFee, int membershipMonths, PatronTypeLimits limits, int deposit)
    {
        Name = name;
        EnrolmentFee = enrolmentFee;
        MembershipMonths = membershipMonths;
        Limits = limits;
        Deposit = deposit;
    }

    public string Name
    {
        get;
    }

    public decimal EnrolmentFee
    {
        get;
    }

    public int MembershipMonths
    {
        get;
    }

    public PatronTypeLimits Limits
    {
        get;
    }

    /// <summary>The deposit, a whole amount, which Koha stores as the category's checkout charge limit (brief 030, rule 1).</summary>
    public int Deposit
    {
        get;
    }

    /// <summary>
    /// Checks the body, then the ten values in the order of the table of brief 004, part 3, then the deposit, which is
    /// the last property of the contract's <c>NewPatronType</c>, and names the first that is not valid.
    /// The name is checked after the white space around it is removed, as <see cref="string.Trim()"/> removes it, and
    /// its length is counted in UTF-16 code units (brief 003, part 3).
    /// </summary>
    public static bool TryCreate(
        AddPatronTypeRequest request,
        [NotNullWhen(true)] out NewPatronType? patronType,
        out PatronTypeField invalidField)
    {
        ArgumentNullException.ThrowIfNull(request);

        patronType = null;
        if (request.IsMalformed)
        {
            invalidField = PatronTypeField.Body;
            return false;
        }

        var name = request.Name?.Trim();
        if (name is not { Length: >= 1 and <= 50 })
        {
            invalidField = PatronTypeField.Name;
            return false;
        }

        if (!PatronTypeLimits.TryReadBookLimit(request.BookLimit, out _))
        {
            invalidField = PatronTypeField.BookLimit;
            return false;
        }

        if (!NumberLiteral.TryReadAmount(request.EnrolmentFee, 0m, 9999.99m, out var enrolmentFee))
        {
            invalidField = PatronTypeField.EnrolmentFee;
            return false;
        }

        // Brief 028, rule 7: a month of 30 days or a year of 365 days.
        if (!NumberLiteral.TryReadWholeNumber(request.MembershipMonths, 1, 12, out var membershipMonths)
            || membershipMonths is not (1 or 12))
        {
            invalidField = PatronTypeField.MembershipMonths;
            return false;
        }

        if (!PatronTypeLimits.TryCreate(
            request.BookLimit,
            request.LoanDays,
            request.Renewals,
            request.RenewalDays,
            request.FinePerDay,
            request.ReservationsAllowed,
            request.PickupDays,
            out var limits,
            out invalidField))
        {
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(request.Deposit, 0, MaxDeposit, out var deposit))
        {
            invalidField = PatronTypeField.Deposit;
            return false;
        }

        patronType = new NewPatronType(name, enrolmentFee, membershipMonths, limits, deposit);
        return true;
    }
}
