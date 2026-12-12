namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to get patron: the patron's Koha number as the client sent it, not yet validated.
/// </summary>
public sealed record GetPatronRequest(string? Id);
