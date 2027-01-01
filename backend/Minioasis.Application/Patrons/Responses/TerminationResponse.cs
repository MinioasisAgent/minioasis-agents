using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The answer of a termination that stored the attribute <c>TERMINATED</c> (brief 030, part 3, and part 5).
/// </summary>
/// <param name="StoppedAt">
/// The step that failed although the patron is terminated, or <c>null</c> when every write succeeded (brief 060, part
/// 5).
/// </param>
public sealed record TerminationResponse(TerminationPayment Payment, MoneyStep? StoppedAt);
