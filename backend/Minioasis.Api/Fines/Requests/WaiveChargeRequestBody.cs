namespace Minioasis.Api.Fines.Requests;

/// <summary>
/// The body of <c>waiveCharge</c> (brief 022, part 3). Application checks that the reason has 1 to 200 characters after
/// trimming (CD-002).
/// </summary>
internal sealed record WaiveChargeRequestBody(string? Reason);
