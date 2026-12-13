namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// The renewal of a patron's membership with one patron type (brief 029, part 2, step 4, and rule 6).
/// </summary>
/// <param name="Start">The day after the expiration date, or today for an expired membership.</param>
/// <param name="End">The last day of the new term: <paramref name="Start"/> plus 29 or 364 days.</param>
/// <param name="Fee">The type's whole enrolment fee.</param>
/// <param name="TypeChangesOn">
/// <c>null</c> when the type is the current one; today when it changes at once; otherwise the day it is booked from.
/// </param>
/// <param name="DepositDifference">
/// The type's deposit minus the deposit of the current type, or the type's whole deposit for a terminated patron
/// (brief 030, rule 9).
/// </param>
public sealed record RenewalOptionResponse(
    string PatronTypeId,
    string PatronTypeName,
    DateOnly Start,
    DateOnly End,
    decimal Fee,
    DateOnly? TypeChangesOn,
    decimal DepositDifference);
