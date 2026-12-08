using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// One member of <c>searchMembers</c>'s 200, the schema <c>MemberSummary</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record MemberSummaryBody(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Ic,
    string? Mobile,
    string MemberTypeName,
    string? ExpiryDate,
    bool Expired)
{
    public static MemberSummaryBody From(MemberSummaryResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberSummaryBody(
            response.Id,
            response.CardNumber,
            response.FirstName,
            response.LastName,
            response.ChineseName,
            response.Ic,
            response.Mobile,
            response.MemberTypeName,
            response.ExpiryDate,
            response.Expired);
    }
}
