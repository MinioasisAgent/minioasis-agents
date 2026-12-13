namespace Minioasis.Application.Fines.Models;

/// <summary>
/// A loan whose fine is estimated: its due date-time with the library system's own offset from UTC, and the price of
/// the copy, or null when the copy has none (brief 031, rules 5 and 6).
/// </summary>
public sealed record LateLoan(DateTimeOffset DueAt, decimal? Price);
