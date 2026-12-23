namespace Minioasis.Application.Returns.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to return a book (brief 008, part 3, rule 3; brief 055, rule 5).
/// </summary>
public enum ReturnBookOutcome
{
    Returned = 1,
    BookNotFound,
    NotOnLoan,
    Refused,
    Withdrawn,
}
