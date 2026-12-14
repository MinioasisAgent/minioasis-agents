namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to mark a lost copy as found (brief 031, <c>markCopyFound</c>): the title's number and the copy's number,
/// exactly as they appeared in the route.
/// </summary>
public sealed record MarkCopyFoundRequest(string? Id, string? CopyId);
