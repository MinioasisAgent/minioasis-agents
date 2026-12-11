using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Renewals.Errors;

/// <summary>
/// The errors of the renewal capability that a client can act on (brief 021, part 3).
/// </summary>
[ErrorDefinitions]
public static class RenewalErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("renewals.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("renewals.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBarcode =
        new("renewals.invalid_barcode", ApplicationErrorCategory.Validation);

    /// <summary>No item has the barcode. The placeholder <c>{barcode}</c> holds the barcode without the white space around it.</summary>
    public static readonly ApplicationErrorDefinition BookNotFound =
        new("renewals.book_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition NotOnLoan =
        new("renewals.not_on_loan", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition PatronExpired =
        new("renewals.patron_expired", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition LimitReached =
        new("renewals.limit_reached", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition Reserved =
        new("renewals.reserved", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition Overdue =
        new("renewals.overdue", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronBlocked =
        new("renewals.patron_blocked", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronOwes =
        new("renewals.patron_owes", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition TooSoon =
        new("renewals.too_soon", ApplicationErrorCategory.Conflict);

    /// <summary>Koha refused for a reason that no other code names. The placeholder <c>{reason}</c> holds Koha's code (rule 6).</summary>
    public static readonly ApplicationErrorDefinition Refused =
        new("renewals.refused", ApplicationErrorCategory.Conflict);
}
