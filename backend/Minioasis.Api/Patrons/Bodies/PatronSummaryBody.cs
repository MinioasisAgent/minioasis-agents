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
    string? ExpiryDate,
    bool Expired)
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
            response.ExpiryDate,
            response.Expired);
    }
}
