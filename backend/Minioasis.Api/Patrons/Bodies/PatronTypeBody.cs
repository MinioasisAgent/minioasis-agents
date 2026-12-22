using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// One entry of <c>listPatronTypes</c>, and the answer of <c>addPatronType</c>: the schema <c>PatronType</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
/// <remarks>
/// The membership length comes from the patron category, and the seven limits and the fine cap from Koha's circulation
/// rules (brief 004, part 3; brief 023, part 3; brief 051, rule 3). Each of the nine is <c>null</c> when Koha holds no
/// usable value for it. <c>fineCapToSet</c> is the fine cap of brief 051, rule 1, or <c>null</c> when there is none.
/// <c>fineStopsAtPrice</c> is the price limit that Koha holds, and <c>fineStopsAtPriceToSet</c> that of brief 051, rule
/// 2.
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
    decimal? FineCap,
    decimal? FineCapToSet,
    bool FineStopsAtPrice,
    bool FineStopsAtPriceToSet,
    int? ReservationsAllowed,
    int? PickupDays,
    DateOnly? NewMembershipEnd,
    int? Deposit)
{
    public static PatronTypeBody From(PatronTypeResponse response)
    {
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
            response.FineCap,
            response.FineCapToSet,
            response.FineStopsAtPrice,
            response.FineStopsAtPriceToSet,
            response.ReservationsAllowed,
            response.PickupDays,
            response.NewMembershipEnd,
            response.Deposit);
    }
}
