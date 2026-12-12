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
/// <param name="NextPatronTypeId">
/// The patron type booked at a renewal (brief 029, rule 8), or null when none is booked or the stored booking cannot be
/// read.
/// </param>
/// <param name="NextPatronTypeFrom">The day the booked type starts, or null with <paramref name="NextPatronTypeId"/>.</param>
public sealed record GetPatronResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? DateEnrolled,
    string? ExpiryDate,
    string? PatronTypeId,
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
    bool Expired,
    string? NextPatronTypeId = null,
    DateOnly? NextPatronTypeFrom = null);
