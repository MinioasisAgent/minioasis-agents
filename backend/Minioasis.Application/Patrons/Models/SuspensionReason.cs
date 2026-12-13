namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// Why a patron is suspended (brief 030, rule 2). When both apply, the expired membership is named.
/// </summary>
public enum SuspensionReason
{
    /// <summary>The membership has expired.</summary>
    Expired = 1,

    /// <summary>The patron owes at least the deposit of the patron's type.</summary>
    Owes,
}
