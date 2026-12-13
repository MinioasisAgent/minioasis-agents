using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The current loan of a copy, as the library system gives it when it lists a title's copies (brief 031, part 3): the
/// borrowing patron, whose category the estimate needs, and the due date-time with the library system's own offset
/// from UTC. No patron data reaches an answer.
/// </summary>
public sealed record CopyLoan(PatronId PatronId, DateTimeOffset DueAt);
