namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The status of a patron (brief 030, rule 2).
/// </summary>
/// <param name="SuspendedBecause">Why the patron is suspended, or <c>null</c> unless <paramref name="State"/> is suspended.</param>
/// <param name="Owed">The patron's balance in the library system rounded to two decimal places, and 0 when it is not above 0.</param>
/// <param name="Deposit">The deposit of the patron's type, 0 when the library system holds none.</param>
/// <param name="TerminatedOn">The day of the termination, or <c>null</c>.</param>
/// <param name="TerminationReason">The reason of the termination, or <c>null</c>.</param>
/// <param name="TerminationExplanation">The rule that was broken, as <see cref="PatronTermination.Explanation"/>, or <c>null</c>.</param>
/// <param name="Donated">The amount donated, as <see cref="PatronTermination.Donated"/>, or <c>null</c>.</param>
public sealed record PatronStatus(
    PatronState State,
    SuspensionReason? SuspendedBecause,
    decimal Owed,
    decimal Deposit,
    DateOnly? TerminatedOn,
    TerminationReason? TerminationReason,
    string? TerminationExplanation = null,
    decimal? Donated = null)
{
    /// <summary>Whether the patron owes something and at least the deposit, whatever the state (rule 3).</summary>
    public bool OwesDeposit => Owed > 0m && Owed >= Deposit;
}
