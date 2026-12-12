using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Errors;

/// <summary>
/// The errors of the patron type capability that a client can act on (brief 004, part 3; brief 023, part 3; brief 028, part 3).
/// </summary>
[ErrorDefinitions]
public static class PatronTypeErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("patron_types.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidName =
        new("patron_types.invalid_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBookLimit =
        new("patron_types.invalid_book_limit", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidEnrolmentFee =
        new("patron_types.invalid_enrolment_fee", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMembershipMonths =
        new("patron_types.invalid_membership_months", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidLoanDays =
        new("patron_types.invalid_loan_days", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRenewals =
        new("patron_types.invalid_renewals", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRenewalDays =
        new("patron_types.invalid_renewal_days", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidFinePerDay =
        new("patron_types.invalid_fine_per_day", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidReservations =
        new("patron_types.invalid_reservations", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPickupDays =
        new("patron_types.invalid_pickup_days", ApplicationErrorCategory.Validation);

    /// <summary>A deposit that is not a whole number from 0 to 99999 (brief 030, part 3).</summary>
    public static readonly ApplicationErrorDefinition InvalidDeposit =
        new("patron_types.invalid_deposit", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NameTaken =
        new("patron_types.name_taken", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition NotFound =
        new("patron_types.not_found", ApplicationErrorCategory.NotFound);

    /// <summary>A fine per day that differs from the usable fine that Koha already holds (brief 028, rule 6).</summary>
    public static readonly ApplicationErrorDefinition FineFixed =
        new("patron_types.fine_fixed", ApplicationErrorCategory.Conflict);
}
