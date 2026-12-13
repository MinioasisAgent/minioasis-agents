namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A copy of a title with its circulation facts, as the library system gives them when it lists the title's copies
/// (brief 027; brief 031).
/// </summary>
/// <param name="Copy">The copy's fields.</param>
/// <param name="Status">The library system's status codes of the copy, unchanged and in its order (rule 1).</param>
/// <param name="Checkouts">How often and how recently the copy was checked out (rule 2).</param>
/// <param name="Loan">The copy's current loan, or null when it is not on loan (brief 031, rule 5).</param>
public sealed record CopyWithCirculation(StoredCopy Copy, IReadOnlyList<string> Status, CheckoutSummary Checkouts, CopyLoan? Loan);
