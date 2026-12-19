namespace Minioasis.Api.Fines.Requests;

/// <summary>
/// The body of <c>payFines</c> (brief 022, part 3). Application checks that the amount is above 0 with at most two
/// decimal places (CD-002).
/// </summary>
internal sealed record PayFinesRequestBody(decimal? Amount);
