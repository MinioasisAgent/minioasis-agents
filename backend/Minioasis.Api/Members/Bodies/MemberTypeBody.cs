using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// One entry of <c>listMemberTypes</c>, the schema <c>MemberType</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
/// <remarks>
/// The six values after <see cref="EnrolmentFee"/> come from Koha's circulation rules, which brief 004 reads. Until
/// brief 004 is built, the contract says that each of them is <c>null</c>.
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
            MembershipMonths: null,
            BookLimit: null,
            LoanDays: null,
            Renewals: null,
            RenewalDays: null,
            FinePerDay: null);
    }
}
