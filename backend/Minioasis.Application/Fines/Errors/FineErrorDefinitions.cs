using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.Errors;

/// <summary>
/// The errors of the fines capability that a client can act on (briefs 022, 030, 037, 060, and 061, part 3).
/// </summary>
public static class FineErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("fines.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("fines.invalid_page", ApplicationErrorCategory.Validation);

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

    /// <summary>The charge is a deposit entry, which is never waived (brief 060, part 3).</summary>
    public static readonly ApplicationErrorDefinition NotWaivable =
        new("fines.not_waivable", ApplicationErrorCategory.Conflict);

    /// <summary>The placeholder <c>{amount}</c> holds the unapplied credit, with two decimal places.</summary>
    public static readonly ApplicationErrorDefinition UnappliedCredit =
        new("fines.unapplied_credit", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition CreditNotFound =
        new("fines.credit_not_found", ApplicationErrorCategory.NotFound);

    /// <summary>The entry is of a kind or in a state that cannot be corrected, or it was corrected already (brief 061, rule 1).</summary>
    public static readonly ApplicationErrorDefinition NotCorrectable =
        new("fines.not_correctable", ApplicationErrorCategory.Conflict);

    /// <summary>The placeholder <c>{amount}</c> holds what can still be corrected of the entry, with two decimal places.</summary>
    public static readonly ApplicationErrorDefinition CorrectionChanged =
        new("fines.correction_changed", ApplicationErrorCategory.Conflict);
}
