namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The termination of a patron, as the attribute <c>TERMINATED</c> holds it (brief 030, rule 6). The patron is
/// terminated whatever the value holds; a value that cannot be read gives no date and no reason.
/// </summary>
/// <param name="On">The day of the termination, or <c>null</c> when the value cannot be read.</param>
/// <param name="Reason">The reason, or <c>null</c> when the value cannot be read.</param>
public sealed record PatronTermination(DateOnly? On, TerminationReason? Reason);
