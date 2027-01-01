namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The step at which the recording of the money of an action stopped, after an earlier write of the action succeeded
/// (brief 060, part 5).
/// </summary>
public enum MoneyStep
{
    /// <summary>A write of the deposit: the <c>DEPOSIT</c> charge, or an entry that takes money out of the deposit.</summary>
    Deposit = 1,

    /// <summary>The payment.</summary>
    Payment,
}
