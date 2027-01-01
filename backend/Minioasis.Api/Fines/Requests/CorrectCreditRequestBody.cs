namespace Minioasis.Api.Fines.Requests;

/// <summary>
/// The body of <c>correctCredit</c> (brief 061, part 3). Application checks the reason and the amounts (CD-002).
/// </summary>
internal sealed record CorrectCreditRequestBody(string? Reason, decimal? Amount, decimal? Correctable);
