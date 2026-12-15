namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// Why a patron is suspended (brief 036, rule 2). When several apply, the first of this list is named.
/// </summary>
public enum SuspensionReason
{
    /// <summary>The membership has expired.</summary>
    Expired = 1,

    /// <summary>The patron owes at least the deposit of the patron's type.</summary>
    Owes,

    /// <summary>What the patron owes and the fine so far of the late books together reach the deposit.</summary>
    LateBooks,
}
