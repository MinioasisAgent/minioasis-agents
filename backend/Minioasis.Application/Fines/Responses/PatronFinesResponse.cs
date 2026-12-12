namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// What a patron owes, the unapplied credit, and the estimate for late books (brief 022, part 3). Every amount is
/// rounded to two decimal places.
/// </summary>
public sealed record PatronFinesResponse(
    decimal Owed,
    decimal UnappliedCredit,
    IReadOnlyList<LateBookResponse> LateBooks,
    decimal LateBooksEstimate);
