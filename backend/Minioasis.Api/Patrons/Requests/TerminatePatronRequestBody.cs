namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// The body of <c>terminatePatron</c> (brief 030, part 3). Application checks the reason and that the amount owed is 0
/// or more with at most two decimal places (CD-002).
/// </summary>
internal sealed record TerminatePatronRequestBody(string? Reason, decimal? Owed);
