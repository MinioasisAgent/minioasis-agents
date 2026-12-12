using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron's record. Every value except the Koha number and <paramref name="Expired"/> is null when the library
/// system holds none.
/// </summary>
/// <param name="Expired">
/// The library system's own value of whether the membership has expired, never computed from the expiry date (brief
/// 017, rule 1).
/// </param>
public sealed record GetPatronResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? DateEnrolled,
    string? ExpiryDate,
    string? PatronTypeId,
    string? GroupId,
    PatronGender? Gender,
    string? Ic,
    string? Mobile,
    string? Email,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Postcode,
    string? Country,
    string? Note,
    bool Expired);
