namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to mark a copy as lost (brief 031, <c>markCopyLost</c>): the title's number and the copy's number, exactly
/// as they appeared in the route.
/// </summary>
public sealed record MarkCopyLostRequest(string? Id, string? CopyId);
