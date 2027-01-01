namespace Minioasis.Application.Fines.Models;

/// <summary>
/// One charge that still owes something, as the totals of the patron's account list it (brief 030, step 7; brief 037,
/// rule 2; brief 060, rule 8).
/// </summary>
/// <param name="Id">Koha's account line number.</param>
/// <param name="DebitType">Koha's debit type, such as <c>OVERDUE</c>, or <c>null</c> when Koha sends none.</param>
/// <param name="Owed">The amount still owed, not rounded.</param>
/// <param name="Status">Koha's status of the debit, such as <c>UNRETURNED</c>, or <c>null</c> when Koha holds none.</param>
/// <param name="CheckoutId">Koha's number of the current loan that the charge belongs to, or <c>null</c>.</param>
public sealed record OwedCharge(int Id, string? DebitType, decimal Owed, string? Status, int? CheckoutId);
