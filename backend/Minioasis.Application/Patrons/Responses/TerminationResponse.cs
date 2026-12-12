using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The answer of a termination that stored the attribute <c>TERMINATED</c> (brief 030, part 3, and part 5).
/// </summary>
/// <param name="PaymentFailed">True when the patron is terminated but the payment of the fines failed.</param>
public sealed record TerminationResponse(TerminationPayment Payment, bool PaymentFailed);
