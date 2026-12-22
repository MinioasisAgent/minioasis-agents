using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The current loan of a copy, as the library system gives it when it lists a title's copies: the loan's own number and
/// the borrowing patron, whose type and unreturned fines decide whether the copy counts as lost (brief 051, rule 4), and
/// the due date-time with the library system's own offset from UTC. No patron data reaches an answer.
/// </summary>
public sealed record CopyLoan(LoanId LoanId, PatronId PatronId, DateTimeOffset DueAt);
