namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The estimate of one late loan (brief 022, part 3, rule 7).
/// </summary>
/// <param name="DueDate">The calendar date of the due date-time.</param>
/// <param name="DaysLate">The days late, less the closed days.</param>
/// <param name="EstimatedFine">The estimate, at most the copy's price when the rules say so (brief 031, rule 6).</param>
/// <param name="CountsAsLost">Whether the copy counts as lost (brief 031, rule 5).</param>
public sealed record LateLoanEstimate(DateOnly DueDate, int DaysLate, decimal EstimatedFine, bool CountsAsLost);
