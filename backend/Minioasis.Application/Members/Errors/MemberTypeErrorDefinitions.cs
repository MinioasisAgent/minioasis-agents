using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Members.Errors;

/// <summary>
/// The errors of the member type capability that a client can act on (brief 004, part 3).
/// </summary>
[ErrorDefinitions]
public static class MemberTypeErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("member_types.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidName =
        new("member_types.invalid_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBookLimit =
        new("member_types.invalid_book_limit", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidEnrolmentFee =
        new("member_types.invalid_enrolment_fee", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMembershipMonths =
        new("member_types.invalid_membership_months", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidLoanDays =
        new("member_types.invalid_loan_days", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRenewals =
        new("member_types.invalid_renewals", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRenewalDays =
        new("member_types.invalid_renewal_days", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidFinePerDay =
        new("member_types.invalid_fine_per_day", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NameTaken =
        new("member_types.name_taken", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition NotFound =
        new("member_types.not_found", ApplicationErrorCategory.NotFound);
}
