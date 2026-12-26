using Minioasis.Application.Patrons.Models;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The schema <c>PatronStatus</c> of <c>contracts/minioasis.openapi.json</c> (brief 030, rule 2). <c>terminatedOn</c> is
/// written as <c>YYYY-MM-DD</c>.
/// </summary>
internal sealed record PatronStatusBody(
    string State,
    string? SuspendedBecause,
    decimal Owed,
    decimal Deposit,
    DateOnly? TerminatedOn,
    string? TerminationReason,
    string? TerminationExplanation,
    decimal? Donated)
{
    public static PatronStatusBody From(PatronStatus status)
    {
        return new PatronStatusBody(
            StateName(status.State),
            status.SuspendedBecause switch
            {
                null => null,
                SuspensionReason.Expired => "expired",
                SuspensionReason.Owes => "owes",
                _ => throw new ArgumentOutOfRangeException(nameof(status), status.SuspendedBecause, "No such reason."),
            },
            status.Owed,
            status.Deposit,
            status.TerminatedOn,
            status.TerminationReason switch
            {
                null => null,
                Application.Patrons.Models.TerminationReason.DepositWithdrawn => "deposit_withdrawn",
                Application.Patrons.Models.TerminationReason.DepositDonated => "deposit_donated",
                Application.Patrons.Models.TerminationReason.RulesBroken => "rules_broken",
                _ => throw new ArgumentOutOfRangeException(nameof(status), status.TerminationReason, "No such reason."),
            },
            status.TerminationExplanation,
            status.Donated);
    }

    public static string StateName(PatronState state) => state switch
    {
        PatronState.Active => "active",
        PatronState.Suspended => "suspended",
        PatronState.Terminated => "terminated",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "No such state."),
    };
}
