namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The state of the one payment of the enrolment fee and the deposit after an add (brief 003, part 3; brief 060, rule
/// 2).
/// </summary>
public enum EnrolmentFeePayment
{
    /// <summary>The fee and the deposit of the patron type are 0, and no payment was sent.</summary>
    None = 1,

    /// <summary>Koha confirmed the payment.</summary>
    Recorded,

    /// <summary>The payment was not sent, because an earlier step failed, or it failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
