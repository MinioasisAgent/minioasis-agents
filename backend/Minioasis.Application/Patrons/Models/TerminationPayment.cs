namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The state of the payment of what the patron owes above the deposit held after a termination, as in brief 003 (brief
/// 030, part 3; brief 060, rule 5).
/// </summary>
public enum TerminationPayment
{
    /// <summary>No payment was due: the reason is "rules broken", or the deposit held covers what the patron owed.</summary>
    None = 1,

    /// <summary>Koha confirmed the payment.</summary>
    Recorded,

    /// <summary>The payment was not sent, because a write of the deposit failed, or it failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
