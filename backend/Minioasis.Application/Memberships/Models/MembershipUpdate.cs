namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The values that one change of a patron's record writes (brief 029, rules 5, 7, and 9). Every other value of the
/// record, the patron's attributes included, stays as the library system holds it.
/// </summary>
/// <param name="CategoryCode">The patron's category after the change, which may be the current one.</param>
/// <param name="ExpiryDate">The new expiration date, or <c>null</c> to keep the stored one.</param>
/// <param name="DateRenewed">The day of the renewal, or <c>null</c> to keep the stored one.</param>
public sealed record MembershipUpdate(string CategoryCode, DateOnly? ExpiryDate, DateOnly? DateRenewed);
