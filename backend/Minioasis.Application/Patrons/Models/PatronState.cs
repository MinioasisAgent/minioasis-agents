namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The three statuses of a patron (brief 030, step 4, and rule 2).
/// </summary>
public enum PatronState
{
    Active = 1,

    /// <summary>The membership has expired, or the patron owes at least the deposit of the patron's type.</summary>
    Suspended,

    /// <summary>Staff terminated the patron: the patron has the attribute <c>TERMINATED</c>.</summary>
    Terminated,
}
