using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Members.Errors;

/// <summary>
/// The errors of the member capability that a client can act on (brief 003, part 3; brief 006, part 3).
/// </summary>
[ErrorDefinitions]
public static class MemberErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("members.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidFirstName =
        new("members.invalid_first_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidLastName =
        new("members.invalid_last_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidChineseName =
        new("members.invalid_chinese_name", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidDateEnrolled =
        new("members.invalid_date_enrolled", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidExpiryDate =
        new("members.invalid_expiry_date", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMemberType =
        new("members.invalid_member_type", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidGroup =
        new("members.invalid_group", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidGender =
        new("members.invalid_gender", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidIc =
        new("members.invalid_ic", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMobile =
        new("members.invalid_mobile", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidEmail =
        new("members.invalid_email", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidAddress =
        new("members.invalid_address", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidNote =
        new("members.invalid_note", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition IcAlreadyRegistered =
        new("members.ic_already_registered", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("members.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("members.not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("members.invalid_search", ApplicationErrorCategory.Validation);
}
