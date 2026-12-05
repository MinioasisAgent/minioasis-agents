using Minioasis.Application.Members.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Models;

/// <summary>
/// A member type to add: the name without the white space around it, the enrolment fee, the membership length, and
/// the five limits, each valid by the field rules of brief 004, part 3.
/// </summary>
public sealed record NewMemberType
{
    private NewMemberType(string name, decimal enrolmentFee, int membershipMonths, MemberTypeLimits limits)
    {
        Name = name;
        EnrolmentFee = enrolmentFee;
        MembershipMonths = membershipMonths;
        Limits = limits;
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

    public MemberTypeLimits Limits
    {
        get;
    }

    /// <summary>
    /// Checks the body, then the eight values in the order of the table of brief 004, part 3, and names the first that is not valid.
    /// The name is checked after the white space around it is removed, as <see cref="string.Trim()"/> removes it, and
    /// its length is counted in UTF-16 code units (brief 003, part 3).
    /// </summary>
    public static bool TryCreate(
        AddMemberTypeRequest request,
        [NotNullWhen(true)] out NewMemberType? memberType,
        out MemberTypeField invalidField)
    {
        ArgumentNullException.ThrowIfNull(request);

        memberType = null;
        if (request.IsMalformed)
        {
            invalidField = MemberTypeField.Body;
            return false;
        }

        var name = request.Name?.Trim();
        if (name is not { Length: >= 1 and <= 50 })
        {
            invalidField = MemberTypeField.Name;
            return false;
        }

        if (!MemberTypeLimits.TryReadBookLimit(request.BookLimit, out _))
        {
            invalidField = MemberTypeField.BookLimit;
            return false;
        }

        if (!NumberLiteral.TryReadAmount(request.EnrolmentFee, 0m, 9999.99m, out var enrolmentFee))
        {
            invalidField = MemberTypeField.EnrolmentFee;
            return false;
        }

        if (!NumberLiteral.TryReadWholeNumber(request.MembershipMonths, 1, 120, out var membershipMonths))
        {
            invalidField = MemberTypeField.MembershipMonths;
            return false;
        }

        if (!MemberTypeLimits.TryCreate(
            request.BookLimit,
            request.LoanDays,
            request.Renewals,
            request.RenewalDays,
            request.FinePerDay,
            out var limits,
            out invalidField))
        {
            return false;
        }

        memberType = new NewMemberType(name, enrolmentFee, membershipMonths, limits);
        return true;
    }
}
