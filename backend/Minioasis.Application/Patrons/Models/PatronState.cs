namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The three statuses of a patron (brief 030, step 4, and rule 2).
/// </summary>
public enum PatronState
{
    Active = 1,

    /// <summary>
    /// The membership has expired, or what the patron owes, alone or with the fine so far of the late books, reaches the
    /// deposit of the patron's type (brief 036, rule 2).
    /// </summary>
    Suspended,

    /// <summary>Staff terminated the patron: the patron has the attribute <c>TERMINATED</c>.</summary>
    Terminated,
}
