using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Members.Responses;

/// <summary>
/// One member's record. Every value except the Koha number is null when the library system holds none.
/// </summary>
public sealed record GetMemberResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? DateEnrolled,
    string? ExpiryDate,
    string? MemberTypeId,
    string? GroupId,
    MemberGender? Gender,
    string? Ic,
    string? Mobile,
    string? Email,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Postcode,
    string? Country,
    string? Note);
