namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The status of a patron (brief 030, rule 2, as brief 036, rule 2, changes it).
/// </summary>
/// <param name="SuspendedBecause">Why the patron is suspended, or <c>null</c> unless <paramref name="State"/> is suspended.</param>
/// <param name="Owed">The patron's balance in the library system rounded to two decimal places, and 0 when it is not above 0.</param>
/// <param name="Deposit">The deposit of the patron's type, 0 when the library system holds none.</param>
/// <param name="LateFinesSoFar">
/// The fine so far of the patron's late books not yet returned (brief 036, rule 1), rounded to two decimal places.
/// </param>
/// <param name="TerminatedOn">The day of the termination, or <c>null</c>.</param>
/// <param name="TerminationReason">The reason of the termination, or <c>null</c>.</param>
public sealed record PatronStatus(
    PatronState State,
    SuspensionReason? SuspendedBecause,
    decimal Owed,
    decimal Deposit,
    decimal LateFinesSoFar,
    DateOnly? TerminatedOn,
    TerminationReason? TerminationReason);
