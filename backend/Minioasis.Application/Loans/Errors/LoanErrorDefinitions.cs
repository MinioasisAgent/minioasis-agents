using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Loans.Errors;

/// <summary>
/// The errors of the loan capability that a client can act on (brief 007, part 3).
/// </summary>
[ErrorDefinitions]
public static class LoanErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("loans.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBarcode =
        new("loans.invalid_barcode", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition ItemNotFound =
        new("loans.item_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition AlreadyOnLoan =
        new("loans.already_on_loan", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronExpired =
        new("loans.patron_expired", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronBlocked =
        new("loans.patron_blocked", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronOwes =
        new("loans.patron_owes", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition TooMany =
        new("loans.too_many", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition OnLoanToAnother =
        new("loans.on_loan_to_another", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition Reserved =
        new("loans.reserved", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition NotForLoan =
        new("loans.not_for_loan", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// Koha refused for a reason that no other code names. The placeholder <c>{reasons}</c> holds Koha's codes; when
    /// Koha named none, the error leaves it out and the message's own default text fills it (rule 6; ER-011).
    /// </summary>
    public static readonly ApplicationErrorDefinition Refused =
        new("loans.refused", ApplicationErrorCategory.Conflict);
}
