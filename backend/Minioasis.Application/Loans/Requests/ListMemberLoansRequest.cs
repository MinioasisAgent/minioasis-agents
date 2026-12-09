namespace Minioasis.Application.Loans.Requests;

/// <summary>
/// The input to list a member's loans: the member id from the route, not yet validated (brief 007, part 3).
/// </summary>
public sealed record ListMemberLoansRequest(string MemberId);
