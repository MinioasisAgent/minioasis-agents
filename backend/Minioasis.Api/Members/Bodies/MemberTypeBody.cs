using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// One entry of <c>listMemberTypes</c>, and the answer of <c>addMemberType</c>: the schema <c>MemberType</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
/// <remarks>
/// The membership length comes from the patron category, and the five limits from Koha's circulation rules (brief
/// 004, part 3). Each of the six is <c>null</c> when Koha holds no usable value for it.
/// </remarks>
internal sealed record MemberTypeBody(
    string Id,
    string Name,
    decimal EnrolmentFee,
    int? MembershipMonths,
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay)
{
    public static MemberTypeBody From(MemberTypeResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberTypeBody(
            response.Id,
            response.Name,
            response.EnrolmentFee,
            response.MembershipMonths,
            response.BookLimit,
            response.LoanDays,
            response.Renewals,
            response.RenewalDays,
            response.FinePerDay);
    }
}
