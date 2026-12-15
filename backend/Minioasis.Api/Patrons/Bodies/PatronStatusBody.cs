using Minioasis.Application.Patrons.Models;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The schema <c>PatronStatus</c> of <c>contracts/minioasis.openapi.json</c> (brief 030, rule 2; brief 036, rule 2).
/// <c>terminatedOn</c> is written as <c>YYYY-MM-DD</c>.
/// </summary>
internal sealed record PatronStatusBody(
    string State,
    string? SuspendedBecause,
    decimal Owed,
    decimal Deposit,
    decimal LateFinesSoFar,
    DateOnly? TerminatedOn,
    string? TerminationReason)
{
    public static PatronStatusBody From(PatronStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return new PatronStatusBody(
            StateName(status.State),
            status.SuspendedBecause switch
            {
                null => null,
                SuspensionReason.Expired => "expired",
                SuspensionReason.Owes => "owes",
                SuspensionReason.LateBooks => "late_books",
                _ => throw new ArgumentOutOfRangeException(nameof(status), status.SuspendedBecause, "No such reason."),
            },
            status.Owed,
            status.Deposit,
            status.LateFinesSoFar,
            status.TerminatedOn,
            ReasonName(status.TerminationReason));
    }

    public static string StateName(PatronState state) => state switch
    {
        PatronState.Active => "active",
        PatronState.Suspended => "suspended",
        PatronState.Terminated => "terminated",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "No such state."),
    };

    private static string? ReasonName(Application.Patrons.Models.TerminationReason? reason) => reason switch
    {
        null => null,
        Application.Patrons.Models.TerminationReason.DepositWithdrawn => "deposit_withdrawn",
        Application.Patrons.Models.TerminationReason.RulesBroken => "rules_broken",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "No such reason."),
    };
}
