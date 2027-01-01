namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to terminate a patron, as the client sent it and not yet validated: the patron's Koha number from the
/// route, and the body's reason, amount owed, deposit held, donated amount, and explanation, each <c>null</c> when it
/// is missing or null (brief 030, part 3; brief 060, part 3).
/// </summary>
public sealed record TerminatePatronRequest(
    string? PatronId,
    string? Reason,
    decimal? Owed,
    decimal? Held,
    decimal? Donated = null,
    string? Explanation = null);
