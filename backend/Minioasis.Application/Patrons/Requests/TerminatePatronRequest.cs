namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to terminate a patron, as the client sent it and not yet validated: the patron's Koha number from the
/// route, and the body's reason and amount owed, each <c>null</c> when it is missing or not of its JSON type (brief
/// 030, part 3).
/// </summary>
public sealed record TerminatePatronRequest(string? PatronId, string? Reason, decimal? Owed);
