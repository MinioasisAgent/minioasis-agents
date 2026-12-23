namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One patron that a search found, as the library system holds it. Each text is <c>null</c> when the library system
/// holds none.
/// </summary>
/// <param name="Id">The patron's Koha number, as a decimal string.</param>
/// <param name="CategoryCode">The code of the patron's Koha patron category.</param>
/// <param name="Gender">The gender, or <c>null</c> when the library system holds neither male nor female.</param>
/// <param name="DateEnrolled">The date enrolled, as the library system holds it.</param>
/// <param name="ExpiryDate">The expiry date as <c>YYYY-MM-DD</c>.</param>
/// <param name="Expired">The library system's own value of whether the membership has expired.</param>
/// <param name="Note">The note for staff, as the library system holds it.</param>
/// <param name="Terminated">Whether the patron has the attribute <c>TERMINATED</c> (brief 030, rule 2).</param>
/// <param name="Balance">The patron's balance in the library system, 0 when it holds none (brief 030, rule 2).</param>
public sealed record FoundPatron(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? IdNumber,
    string? Mobile,
    string CategoryCode,
    PatronGender? Gender,
    string? DateEnrolled,
    string? ExpiryDate,
    bool Expired,
    string? Note,
    bool Terminated = false,
    decimal Balance = 0m);
