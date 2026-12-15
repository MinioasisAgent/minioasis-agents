using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Fines.Models;

/// <summary>A current loan of one patron, with what the fine so far of a late book needs (brief 036, rule 1).</summary>
public sealed record PatronLateLoan(PatronId PatronId, LateLoan Loan);
