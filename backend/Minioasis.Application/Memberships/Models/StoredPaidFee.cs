namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The entry in which the library system stores the fee that a patron paid (brief 029, rule 11).
/// </summary>
/// <param name="Id">The library system's number of the entry, which replacing it needs.</param>
/// <param name="Value">The fee paid, or <c>null</c> when the entry cannot be read.</param>
public sealed record StoredPaidFee(int Id, PaidFee? Value);
