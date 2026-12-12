using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Memberships.Errors;

/// <summary>
/// The errors of the membership capability that a client can act on (brief 029, part 3).
/// </summary>
[ErrorDefinitions]
public static class MembershipErrorDefinitions
{
    /// <summary>The chosen type is not an upgrade for this patron (rule 1).</summary>
    public static readonly ApplicationErrorDefinition NotAnUpgrade =
        new("membership.not_an_upgrade", ApplicationErrorCategory.Conflict);

    /// <summary>An upgrade of a membership that has expired.</summary>
    public static readonly ApplicationErrorDefinition Expired =
        new("membership.expired", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// Another type is booked (rule 8). The placeholder <c>{type}</c> holds the booked type's name, and <c>{date}</c>
    /// the day it starts, as DD/MM/YYYY.
    /// </summary>
    public static readonly ApplicationErrorDefinition TypeBooked =
        new("membership.type_booked", ApplicationErrorCategory.Conflict);

    /// <summary>The amount or the expiration date differs from the calculation (rule 4).</summary>
    public static readonly ApplicationErrorDefinition Changed =
        new("membership.changed", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("membership.invalid_request", ApplicationErrorCategory.Validation);

    /// <summary>From 1 month to 1 year, the credit is larger than the new type's fee.</summary>
    public static readonly ApplicationErrorDefinition CreditExceedsFee =
        new("membership.credit_exceeds_fee", ApplicationErrorCategory.Conflict);
}
