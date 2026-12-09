namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to remove a copy: the title's number and the copy's number, exactly as they appeared in the route.
/// </summary>
public sealed record DeleteCopyRequest(string? Id, string? CopyId);
