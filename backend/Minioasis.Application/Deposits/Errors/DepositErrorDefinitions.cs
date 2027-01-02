using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Deposits.Errors;

/// <summary>
/// The errors of the deposit entries that a client can act on (brief 060, part 3).
/// </summary>
public static class DepositErrorDefinitions
{
    /// <summary>A deposit movement stopped half-way and was not finished (rule 6).</summary>
    public static readonly ApplicationErrorDefinition Unfinished =
        new("deposits.unfinished", ApplicationErrorCategory.Conflict);

    /// <summary>A <c>DEPOSIT</c> charge is unpaid.</summary>
    public static readonly ApplicationErrorDefinition Unpaid =
        new("deposits.unpaid", ApplicationErrorCategory.Conflict);

    /// <summary>The deposit held, or the difference from the deposit due, is not the one that the screen showed.</summary>
    public static readonly ApplicationErrorDefinition Changed =
        new("deposits.changed", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition NothingToFinish =
        new("deposits.nothing_to_finish", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// The charges that wait for their credit exceed the deposit held, so staff first correct the one that was recorded
    /// twice (brief 061, part 5).
    /// </summary>
    public static readonly ApplicationErrorDefinition CannotFinish =
        new("deposits.cannot_finish", ApplicationErrorCategory.Conflict);
}
