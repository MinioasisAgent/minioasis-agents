namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The totals of a patron's account as the library system holds them, not rounded.
/// </summary>
/// <param name="Owed">The total of the charges still owed: Koha's <c>outstanding_debits.total</c>.</param>
/// <param name="UnappliedCredit">
/// The credit not yet set against a charge, as a positive number: Koha's <c>outstanding_credits.total</c>, whose sign
/// the gateway removes.
/// </param>
/// <param name="Balance">The patron's balance: Koha's signed <c>balance</c> (brief 030, rule 2).</param>
/// <param name="OwedCharges">
/// Each charge that owes something: Koha's <c>outstanding_debits.lines</c> (brief 030, step 7; brief 037, rule 2).
/// </param>
public sealed record PatronAccount(
    decimal Owed,
    decimal UnappliedCredit,
    decimal Balance,
    IReadOnlyList<OwedCharge> OwedCharges);
