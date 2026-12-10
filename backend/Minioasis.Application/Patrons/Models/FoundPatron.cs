namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One patron that a search found, as the library system holds it. Each text is <c>null</c> when the library system
/// holds none.
/// </summary>
/// <param name="Id">The patron's Koha number, as a decimal string.</param>
/// <param name="CategoryCode">The code of the patron's Koha patron category.</param>
/// <param name="ExpiryDate">The expiry date as <c>YYYY-MM-DD</c>.</param>
/// <param name="Expired">The library system's own value of whether the membership has expired.</param>
public sealed record FoundPatron(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Ic,
    string? Mobile,
    string CategoryCode,
    string? ExpiryDate,
    bool Expired);
