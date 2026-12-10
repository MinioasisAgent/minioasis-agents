using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The JSON body of <c>getPatron</c>'s 200, the schema <c>PatronRecord</c> of <c>contracts/minioasis.openapi.json</c>.
/// Every property except <see cref="Id"/> and <see cref="Expired"/> may be <c>null</c>.
/// </summary>
internal sealed record PatronRecordBody(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? DateEnrolled,
    string? ExpiryDate,
    string? PatronTypeId,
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
    string? Note,
    bool Expired)
{
    public static PatronRecordBody From(GetPatronResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new PatronRecordBody(
            response.Id,
            response.CardNumber,
            response.FirstName,
            response.LastName,
            response.ChineseName,
            response.DateEnrolled,
            response.ExpiryDate,
            response.PatronTypeId,
            response.GroupId,
            response.Gender switch
            {
                PatronGender.Male => "male",
                PatronGender.Female => "female",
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
            response.Note,
            response.Expired);
    }
}
