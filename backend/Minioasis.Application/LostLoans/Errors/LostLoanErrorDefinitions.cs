using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.LostLoans.Errors;

/// <summary>
/// The errors of marking a loan lost that a client can act on (brief 039, part 3).
/// </summary>
public static class LostLoanErrorDefinitions
{
    /// <summary>Rule 1: the item id is not valid.</summary>
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("lost.invalid_identifier", ApplicationErrorCategory.Validation);

    /// <summary>Rule 2: the patron has no current loan of the item.</summary>
    public static readonly ApplicationErrorDefinition NotOnLoan =
        new("lost.not_on_loan", ApplicationErrorCategory.NotFound);

    /// <summary>Rule 3: the copy has no price above 0.</summary>
    public static readonly ApplicationErrorDefinition NoPrice =
        new("lost.no_price", ApplicationErrorCategory.Conflict);

    /// <summary>Rule 4: the title has a reservation that waits for a copy.</summary>
    public static readonly ApplicationErrorDefinition Reserved =
        new("lost.reserved", ApplicationErrorCategory.Conflict);
}
