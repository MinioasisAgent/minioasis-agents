using Minioasis.Application.Members.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Models;

/// <summary>
/// The five limits of a member type, each valid by the field rules of brief 004, part 3.
/// </summary>
public sealed record MemberTypeLimits
{
    private MemberTypeLimits(int bookLimit, int loanDays, int renewals, int renewalDays, decimal finePerDay)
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
        SetMemberTypeLimitsRequest request,
        [NotNullWhen(true)] out MemberTypeLimits? limits,
        out MemberTypeField invalidField)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IsMalformed)
        {
            limits = null;
            invalidField = MemberTypeField.Body;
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
    /// <see cref="Requests.SetMemberTypeLimitsRequest"/>).
    /// </summary>
    public static bool TryCreate(
        string? bookLimit,
        string? loanDays,
        string? renewals,
        string? renewalDays,
        string? finePerDay,
        [NotNullWhen(true)] out MemberTypeLimits? limits,
        out MemberTypeField invalidField)
    {
        limits = null;
        if (!TryReadBookLimit(bookLimit, out var validBookLimit))
        {
            invalidField = MemberTypeField.BookLimit;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(loanDays, 1, 365, out var validLoanDays))
        {
            invalidField = MemberTypeField.LoanDays;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(renewals, 0, 99, out var validRenewals))
        {
            invalidField = MemberTypeField.Renewals;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(renewalDays, 1, 365, out var validRenewalDays))
        {
            invalidField = MemberTypeField.RenewalDays;
            return false;
        }

        if (!NumberLiteral.TryReadAmount(finePerDay, 0m, 999.99m, out var validFinePerDay))
        {
            invalidField = MemberTypeField.FinePerDay;
            return false;
        }

        invalidField = default;
        limits = new MemberTypeLimits(validBookLimit, validLoanDays, validRenewals, validRenewalDays, validFinePerDay);
        return true;
    }

    /// <summary>
    /// The rule of the book limit alone, for <see cref="NewMemberType"/>, which checks the enrolment fee and the
    /// membership length between the book limit and the other limits.
    /// </summary>
    internal static bool TryReadBookLimit(string? bookLimit, out int value) =>
        NumberLiteral.TryReadWholeNumber(bookLimit, 1, 99, out value);
}
