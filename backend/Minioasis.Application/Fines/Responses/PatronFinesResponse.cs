namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// What a patron owes, the unapplied credit, the estimate for late books (brief 022, part 3), and the sum of the owed
/// amounts of the deferred charges (brief 030, step 7). Every amount is rounded to two decimal places.
/// </summary>
public sealed record PatronFinesResponse(
    decimal Owed,
    decimal UnappliedCredit,
    IReadOnlyList<LateBookResponse> LateBooks,
    decimal LateBooksEstimate,
    decimal DeferredOwed);
