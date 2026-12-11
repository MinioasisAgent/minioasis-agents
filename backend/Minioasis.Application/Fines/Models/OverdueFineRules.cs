namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The effective fine rules of a patron category for all libraries and item types (brief 022, part 3, rule 7).
/// </summary>
/// <param name="Fine">The amount of one charge period (Koha's <c>fine</c>); 0 when Koha holds none.</param>
/// <param name="GraceDays">The grace period in days (Koha's <c>firstremind</c>); 0 when Koha holds none.</param>
/// <param name="ChargePeriod">The days of one charge period (Koha's <c>chargeperiod</c>), or <c>null</c> when empty.</param>
/// <param name="ChargeAtStart">True when Koha's <c>chargeperiod_charge_at</c> is 1: a started period counts whole.</param>
/// <param name="Cap">The largest fine (Koha's <c>overduefinescap</c>); 0 when Koha holds none, which means no cap.</param>
public sealed record OverdueFineRules(decimal Fine, int GraceDays, int? ChargePeriod, bool ChargeAtStart, decimal Cap);
