namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One deferral of a charge: an attribute <c>DEFERRED</c> whose value is the charge number (brief 030, rule 5).
/// </summary>
/// <param name="AttributeId">The library system's number of the stored attribute, which deleting it needs.</param>
/// <param name="ChargeId">The account line number that the value names. It may name a settled charge, or none of the patron's.</param>
public sealed record PatronDeferral(int AttributeId, int ChargeId);
