namespace Minioasis.Application.Members.Responses;

/// <summary>
/// One member type: its code, its name, and its enrolment fee.
/// </summary>
public sealed record MemberTypeResponse(string Id, string Name, decimal EnrolmentFee);
