using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.Errors;

/// <summary>
/// The errors of the fines capability that a client can act on (briefs 022, 030, and 037, part 3).
/// </summary>
[ErrorDefinitions]
public static class FineErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("fines.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("fines.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("fines.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition ChargeNotFound =
        new("fines.charge_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition NothingOwed =
        new("fines.nothing_owed", ApplicationErrorCategory.Conflict);

    /// <summary>The placeholder <c>{amount}</c> holds the amount that can be paid now, with two decimal places (brief 037, rule 5).</summary>
    public static readonly ApplicationErrorDefinition AmountChanged =
        new("fines.amount_changed", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition AlreadySettled =
        new("fines.already_settled", ApplicationErrorCategory.Conflict);

    /// <summary>The charge is the fine of a book still on loan, which is waived after the return (brief 037, rule 3).</summary>
    public static readonly ApplicationErrorDefinition BookNotReturned =
        new("fines.book_not_returned", ApplicationErrorCategory.Conflict);

    /// <summary>The charge is already deferred (brief 030, part 3).</summary>
    public static readonly ApplicationErrorDefinition AlreadyDeferred =
        new("fines.already_deferred", ApplicationErrorCategory.Conflict);

    /// <summary>The charge is not deferred (brief 030, part 3).</summary>
    public static readonly ApplicationErrorDefinition NotDeferred =
        new("fines.not_deferred", ApplicationErrorCategory.Conflict);

    /// <summary>The placeholder <c>{amount}</c> holds the unapplied credit, with two decimal places.</summary>
    public static readonly ApplicationErrorDefinition UnappliedCredit =
        new("fines.unapplied_credit", ApplicationErrorCategory.Conflict);
}
