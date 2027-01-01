namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// A patron's deposit on the Fines tab, the schema <c>PatronDeposit</c> of <c>contracts/minioasis.openapi.json</c>
/// (brief 060, part 3). Every amount is rounded to two decimal places.
/// </summary>
/// <param name="Held">The deposit held, as the patron's account gives it (rule 1).</param>
/// <param name="Due">
/// The deposit of the patron's type, or of the booked type when one is booked; 0 for a terminated patron.
/// </param>
/// <param name="Unpaid">What the patron still owes of the <c>DEPOSIT</c> charges, without that of an unfinished correction
/// (brief 061, rule 5).</param>
/// <param name="Unfinished">Whether a deposit movement or a correction stopped half-way (rule 6; brief 061, rule 5).</param>
public sealed record PatronDepositResponse(decimal Held, decimal Due, decimal Unpaid, bool Unfinished);
