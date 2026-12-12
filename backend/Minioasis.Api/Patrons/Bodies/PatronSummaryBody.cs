using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// One patron of <c>searchPatrons</c>'s 200, the schema <c>PatronSummary</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record PatronSummaryBody(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Ic,
    string? Mobile,
    string PatronTypeName,
    string? Gender,
    string? DateEnrolled,
    string? ExpiryDate,
    bool Expired,
    string? Note,
    string State)
{
    public static PatronSummaryBody From(PatronSummaryResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new PatronSummaryBody(
            response.Id,
            response.CardNumber,
            response.FirstName,
            response.LastName,
            response.ChineseName,
            response.Ic,
            response.Mobile,
            response.PatronTypeName,
            response.Gender switch
            {
                PatronGender.Male => "male",
                PatronGender.Female => "female",
                _ => null,
            },
            response.DateEnrolled,
            response.ExpiryDate,
            response.Expired,
            response.Note,
            PatronStatusBody.StateName(response.State));
    }
}
