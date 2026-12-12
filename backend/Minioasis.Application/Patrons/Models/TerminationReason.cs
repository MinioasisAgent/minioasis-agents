namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// Why staff terminated a patron (brief 030, step 8).
/// </summary>
public enum TerminationReason
{
    /// <summary>The patron withdrew the deposit; the fines are paid from it.</summary>
    DepositWithdrawn = 1,

    /// <summary>The patron broke the rules; the library keeps the deposit, and the fines stay owed.</summary>
    RulesBroken,
}
