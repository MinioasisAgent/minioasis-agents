using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Models;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The current loan of a copy, as the library system gives it when it lists a title's copies: the loan's own number and
/// the borrowing patron, whose type and unreturned fines decide whether the copy counts as lost (brief 051, rule 4), the
/// due date-time with the library system's own offset from UTC, and the borrower as the library system embeds it, or
/// <c>null</c> when it embeds none (brief 027, rule 5).
/// </summary>
public sealed record CopyLoan(LoanId LoanId, PatronId PatronId, DateTimeOffset DueAt, ReturnPatron? Borrower);
