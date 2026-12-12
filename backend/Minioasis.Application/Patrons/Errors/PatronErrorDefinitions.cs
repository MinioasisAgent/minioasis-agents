using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Errors;

/// <summary>
/// The errors of the patron capability that a client can act on (brief 003, part 3; brief 006, part 3; brief 016, part 3).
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

    public static readonly ApplicationErrorDefinition InvalidDateEnrolled =
        new("patrons.invalid_date_enrolled", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidExpiryDate =
        new("patrons.invalid_expiry_date", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPatronType =
        new("patrons.invalid_patron_type", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidGroup =
        new("patrons.invalid_group", ApplicationErrorCategory.Validation);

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

    public static readonly ApplicationErrorDefinition IcAlreadyRegistered =
        new("patrons.ic_already_registered", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("patrons.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("patrons.not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("patrons.invalid_search", ApplicationErrorCategory.Validation);

    /// <summary>A "from" date of the advanced search after its "to" date (brief 025, part 3): the same code, another detail.</summary>
    public static readonly ApplicationErrorDefinition DatesReversed =
        new("patrons.invalid_search", ApplicationErrorCategory.Validation)
        {
            Variant = "dates_reversed"
        };

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("patrons.invalid_page", ApplicationErrorCategory.Validation);
}
