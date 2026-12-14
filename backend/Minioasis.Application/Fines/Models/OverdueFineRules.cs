namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The effective fine rules of a patron category for all libraries and item types (brief 022, part 3, rule 7; brief
/// 031, rule 6).
/// </summary>
/// <param name="Fine">The amount of one charge period (Koha's <c>fine</c>); 0 when Koha holds none.</param>
/// <param name="GraceDays">The grace period in days (Koha's <c>firstremind</c>); 0 when Koha holds none.</param>
/// <param name="ChargePeriod">The days of one charge period (Koha's <c>chargeperiod</c>), or <c>null</c> when empty.</param>
/// <param name="ChargeAtStart">True when Koha's <c>chargeperiod_charge_at</c> is 1: a started period counts whole.</param>
/// <param name="Cap">The largest fine (Koha's <c>overduefinescap</c>); 0 when Koha holds none, which means no cap.</param>
/// <param name="CapToPrice">
/// True when Koha's <c>cap_fine_to_replacement_price</c> is on: the fine is at most the copy's price (brief 031, rule 6).
/// </param>
public sealed record OverdueFineRules(decimal Fine, int GraceDays, int? ChargePeriod, bool ChargeAtStart, decimal Cap, bool CapToPrice);
