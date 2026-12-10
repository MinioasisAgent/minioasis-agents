using Minioasis.Application.Patrons.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The five limits of a patron type, each valid by the field rules of brief 004, part 3.
/// </summary>
public sealed record PatronTypeLimits
{
    private PatronTypeLimits(int bookLimit, int loanDays, int renewals, int renewalDays, decimal finePerDay)
    {
        BookLimit = bookLimit;
        LoanDays = loanDays;
        Renewals = renewals;
        RenewalDays = renewalDays;
        FinePerDay = finePerDay;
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

    /// <summary>
    /// Checks the body of a change of the limits, then the five limits, in the order of the table of brief 004, part
    /// 3, and names the first that is not valid.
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
            out limits,
            out invalidField);
    }

    /// <summary>
    /// Checks the five limits in the order of the table of brief 004, part 3, and names the first that is not valid.
    /// Each argument is the text of a JSON number, or null when the client sent none (see
    /// <see cref="Requests.SetPatronTypeLimitsRequest"/>).
    /// </summary>
    public static bool TryCreate(
        string? bookLimit,
        string? loanDays,
        string? renewals,
        string? renewalDays,
        string? finePerDay,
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

        invalidField = default;
        limits = new PatronTypeLimits(validBookLimit, validLoanDays, validRenewals, validRenewalDays, validFinePerDay);
        return true;
    }

    /// <summary>
    /// The rule of the book limit alone, for <see cref="NewPatronType"/>, which checks the enrolment fee and the
    /// membership length between the book limit and the other limits.
    /// </summary>
    internal static bool TryReadBookLimit(string? bookLimit, out int value) =>
        NumberLiteral.TryReadWholeNumber(bookLimit, 1, 99, out value);
}
