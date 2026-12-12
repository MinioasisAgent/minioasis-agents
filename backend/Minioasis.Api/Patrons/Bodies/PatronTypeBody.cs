using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// One entry of <c>listPatronTypes</c>, and the answer of <c>addPatronType</c>: the schema <c>PatronType</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
/// <remarks>
/// The membership length comes from the patron category, and the seven limits from Koha's circulation rules (brief
/// 004, part 3; brief 023, part 3). Each of the eight is <c>null</c> when Koha holds no usable value for it.
/// <c>newMembershipEnd</c> is written as <c>YYYY-MM-DD</c>, and is <c>null</c> for a type that is not usable (brief 028,
/// rule 5). <c>deposit</c> is <c>null</c> when Koha holds none (brief 030, rule 1).
/// </remarks>
internal sealed record PatronTypeBody(
    string Id,
    string Name,
    decimal EnrolmentFee,
    int? MembershipMonths,
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay,
    int? ReservationsAllowed,
    int? PickupDays,
    DateOnly? NewMembershipEnd,
    int? Deposit)
{
    public static PatronTypeBody From(PatronTypeResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new PatronTypeBody(
            response.Id,
            response.Name,
            response.EnrolmentFee,
            response.MembershipMonths,
            response.BookLimit,
            response.LoanDays,
            response.Renewals,
            response.RenewalDays,
            response.FinePerDay,
            response.ReservationsAllowed,
            response.PickupDays,
            response.NewMembershipEnd,
            response.Deposit);
    }
}
