namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// The body of <c>terminatePatron</c> (brief 030, part 3; brief 060, part 3). Application checks the reason, that the
/// amount owed and the deposit held are 0 or more with at most two decimal places, and the donated amount and the
/// explanation of rule 6 (CD-002).
/// </summary>
internal sealed record TerminatePatronRequestBody(string? Reason, decimal? Owed, decimal? Held, decimal? Donated, string? Explanation);
