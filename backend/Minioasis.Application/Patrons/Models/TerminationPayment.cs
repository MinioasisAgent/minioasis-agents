namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The state of the payment of the fines after a termination, as in brief 003 (brief 030, part 3).
/// </summary>
public enum TerminationPayment
{
    /// <summary>No payment was due: the reason is "rules broken", or the patron owed nothing.</summary>
    None = 1,

    /// <summary>Koha confirmed the payment of the whole amount owed.</summary>
    Recorded,

    /// <summary>The payment failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
