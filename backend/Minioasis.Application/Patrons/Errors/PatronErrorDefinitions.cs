using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Errors;

/// <summary>
/// The errors of the patron capability that a client can act on (brief 003, part 3; brief 006, part 3; brief 016, part 3; brief 028, part 3).
/// </summary>
[ErrorDefinitions]
public static class PatronErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("patrons.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidFirstName =
        new("patrons.invalid_first_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidLastName =
        new("patrons.invalid_last_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidChineseName =
        new("patrons.invalid_chinese_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPatronType =
        new("patrons.invalid_patron_type", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidGender =
        new("patrons.invalid_gender", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidIc =
        new("patrons.invalid_ic", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMobile =
        new("patrons.invalid_mobile", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidEmail =
        new("patrons.invalid_email", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidAddress =
        new("patrons.invalid_address", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidNote =
        new("patrons.invalid_note", ApplicationErrorCategory.Validation);

    /// <summary>The patron type's membership length in Koha is neither 1 nor 12 months (brief 028, rule 2).</summary>
    public static readonly ApplicationErrorDefinition UnusableMembershipLength =
        new("patrons.unusable_membership_length", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition IcAlreadyRegistered =
        new("patrons.ic_already_registered", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("patrons.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("patrons.not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("patrons.invalid_search", ApplicationErrorCategory.Validation);

    /// <summary>A "from" date of the advanced search after its "to" date (brief 025, part 3, and decision 9).</summary>
    public static readonly ApplicationErrorDefinition InvalidDateRange =
        new("patrons.invalid_date_range", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("patrons.invalid_page", ApplicationErrorCategory.Validation);

    /// <summary>The patron has the attribute <c>TERMINATED</c> (brief 030, rules 3, 4, and 6).</summary>
    public static readonly ApplicationErrorDefinition Terminated =
        new("patrons.terminated", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// The patron owes at least the deposit (brief 030, rule 3). The placeholders <c>{owed}</c> and <c>{deposit}</c>
    /// hold the two amounts with two decimal places.
    /// </summary>
    public static readonly ApplicationErrorDefinition OwesDeposit =
        new("patrons.owes_deposit", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// What the patron owes and the fine so far of the late books together reach the deposit, while what the patron owes
    /// alone does not (brief 036, rule 3). The placeholders <c>{owed}</c>, <c>{late}</c>, and <c>{deposit}</c> hold the
    /// three amounts with two decimal places.
    /// </summary>
    public static readonly ApplicationErrorDefinition LateBooksReachDeposit =
        new("patrons.late_books_reach_deposit", ApplicationErrorCategory.Conflict);

    /// <summary>A termination while the patron has a loan or a reservation (brief 030, rule 6).</summary>
    public static readonly ApplicationErrorDefinition LoansOrReservations =
        new("patrons.loans_or_reservations", ApplicationErrorCategory.Conflict);

    /// <summary>The amount owed differs, in cents, from the amount that the termination dialog showed (brief 030, rule 7).</summary>
    public static readonly ApplicationErrorDefinition OwedChanged =
        new("patrons.owed_changed", ApplicationErrorCategory.Conflict);
}
