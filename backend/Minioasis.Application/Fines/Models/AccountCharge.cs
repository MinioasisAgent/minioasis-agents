namespace Minioasis.Application.Fines.Models;

/// <summary>
/// One charge on a patron's account: a Koha debit, with the book it names when the library system still holds it, and the
/// loan it comes from (brief 022, rule 9).
/// </summary>
/// <param name="Id">Koha's account line number.</param>
/// <param name="Date">When the library system recorded the charge, at its own offset from UTC.</param>
/// <param name="DebitType">Koha's debit type, such as <c>OVERDUE</c>, or <c>null</c> when Koha sends none.</param>
/// <param name="ItemId">The item number that the charge names, or <c>null</c>.</param>
/// <param name="TitleId">Koha's bibliographic record number of that item, or <c>null</c> exactly when the title is
/// <c>null</c> (brief 052, rule 1).</param>
/// <param name="Title">The title of that item, or <c>null</c> when the charge names no item that still exists.</param>
/// <param name="Barcode">The barcode of that item, or <c>null</c> as for the title.</param>
/// <param name="Amount">The amount charged, not rounded.</param>
/// <param name="Owed">The amount still owed, not rounded.</param>
/// <param name="Status">Koha's status of the debit, such as <c>UNRETURNED</c>, or <c>null</c> when Koha holds none.</param>
/// <param name="CheckoutId">Koha's number of the current loan that the charge belongs to, or <c>null</c>.</param>
/// <param name="Loan">The loan that the charge comes from, or <c>null</c> when the charge names no item, when no such loan
/// exists, or when the read does not look for it (only the list of charges does).</param>
/// <param name="Note">Koha's internal note of the debit as Koha holds it, or <c>null</c> when Koha sends none.</param>
public sealed record AccountCharge(
    int Id,
    DateTimeOffset Date,
    string? DebitType,
    int? ItemId,
    int? TitleId,
    string? Title,
    string? Barcode,
    decimal Amount,
    decimal Owed,
    string? Status,
    int? CheckoutId,
    ChargeLoan? Loan = null,
    string? Note = null);
