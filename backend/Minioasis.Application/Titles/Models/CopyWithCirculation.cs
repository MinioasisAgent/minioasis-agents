namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A copy of a title with its circulation facts, as the library system gives them when it lists the title's copies
/// (brief 027; brief 031).
/// </summary>
/// <param name="Copy">The copy's fields.</param>
/// <param name="Status">The library system's status codes of the copy, unchanged and in its order (rule 1).</param>
/// <param name="Checkouts">How often and how recently the copy was checked out (rule 2).</param>
/// <param name="Loan">The copy's current loan, or null when it is not on loan (brief 031, rule 5).</param>
/// <param name="DateAdded">The day the library system added the copy, or null (brief 034, decision 4).</param>
/// <param name="LastModified">
/// The library system's time of the copy's last change, at its offset from UTC, or null (brief 034, decision 4).
/// </param>
public sealed record CopyWithCirculation(
    StoredCopy Copy,
    IReadOnlyList<string> Status,
    CheckoutSummary Checkouts,
    CopyLoan? Loan,
    DateOnly? DateAdded,
    DateTimeOffset? LastModified);
