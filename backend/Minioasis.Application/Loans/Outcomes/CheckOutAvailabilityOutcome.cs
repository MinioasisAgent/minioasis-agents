namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What the library system answers when it is asked whether a patron may borrow a copy, with a reservation of the copy
/// for another patron told apart from every other reason (brief 045, part 3, rules 2 to 4).
/// </summary>
public enum CheckOutAvailabilityOutcome
{
    /// <summary>Nothing prevents the loan.</summary>
    Available = 1,

    /// <summary>A reason other than a reservation for another patron prevents the loan; it is one row of brief 007, rule 4.</summary>
    Blocked,

    /// <summary>The only reason is a reservation for another patron that waits in the queue (Koha's <c>RESERVED</c>).</summary>
    ReservedForAnother,

    /// <summary>The only reason is a reservation for another patron for which the copy is set aside (Koha's <c>RESERVE_WAITING</c>).</summary>
    SetAsideForAnother,
}
