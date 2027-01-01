namespace Minioasis.Api.Fines.Requests;

/// <summary>
/// The body of <c>correctCharge</c> (brief 061, part 3). Application checks that the reason has 1 to 200 characters
/// after trimming (CD-002).
/// </summary>
internal sealed record CorrectChargeRequestBody(string? Reason);
