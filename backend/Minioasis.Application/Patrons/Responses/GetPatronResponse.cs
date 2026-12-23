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
/// <param name="Termination">The patron's termination, or null when the patron is not terminated (brief 030, rule 2).</param>
/// <param name="Deferrals">The patron's attributes <c>DEFERRED</c> whose value is a charge number (brief 030, rule 5).</param>
/// <param name="Status">
/// The patron's status, which <c>getPatron</c> calculates (brief 030, rule 2); null as the gateway returns the record.
/// </param>
/// <param name="LastModified">
/// The library system's time of the record's last change, at the offset from UTC that it gave, or null when it holds
/// none (brief 034, step 6).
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
    PatronGender? Gender,
    string? IdNumber,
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
    DateOnly? NextPatronTypeFrom = null,
    PatronTermination? Termination = null,
    IReadOnlyList<PatronDeferral>? Deferrals = null,
    PatronStatus? Status = null,
    DateTimeOffset? LastModified = null);
