namespace Minioasis.Application.Loans.Requests;

/// <summary>
/// The input to list a patron's loans: the patron id from the route, not yet validated (brief 007, part 3).
/// </summary>
public sealed record ListPatronLoansRequest(string PatronId);
