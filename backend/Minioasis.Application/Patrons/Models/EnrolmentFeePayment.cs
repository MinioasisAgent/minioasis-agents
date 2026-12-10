namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The state of the payment of the enrolment fee after an add (brief 003, part 3).
/// </summary>
public enum EnrolmentFeePayment
{
    /// <summary>The fee of the patron type is 0, and no payment was sent.</summary>
    None = 1,

    /// <summary>Koha confirmed the payment.</summary>
    Recorded,

    /// <summary>The payment failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
