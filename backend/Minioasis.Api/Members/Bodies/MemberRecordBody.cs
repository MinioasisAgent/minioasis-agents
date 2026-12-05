using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// The JSON body of <c>getMember</c>'s 200, the schema <c>MemberRecord</c> of <c>contracts/minioasis.openapi.json</c>.
/// Every property except <see cref="Id"/> may be <c>null</c>.
/// </summary>
internal sealed record MemberRecordBody(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? DateEnrolled,
    string? ExpiryDate,
    string? MemberTypeId,
    string? GroupId,
    string? Gender,
    string? Ic,
    string? Mobile,
    string? Email,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Postcode,
    string? Country,
    string? Note)
{
    public static MemberRecordBody From(GetMemberResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberRecordBody(
            response.Id,
            response.CardNumber,
            response.FirstName,
            response.LastName,
            response.ChineseName,
            response.DateEnrolled,
            response.ExpiryDate,
            response.MemberTypeId,
            response.GroupId,
            response.Gender switch
            {
                MemberGender.Male => "male",
                MemberGender.Female => "female",
                _ => null,
            },
            response.Ic,
            response.Mobile,
            response.Email,
            response.AddressLine1,
            response.AddressLine2,
            response.City,
            response.State,
            response.Postcode,
            response.Country,
            response.Note);
    }
}
