namespace Minioasis.Application.Covers.Requests;

/// <summary>
/// The input to delete a cover photo: the title number as the client sent it, not yet validated.
/// </summary>
public sealed record DeleteTitleCoverRequest(string? Id);
