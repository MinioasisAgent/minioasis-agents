namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to mark a damaged copy as repaired (brief 044, <c>markCopyRepaired</c>): the title's number and the copy's
/// number, exactly as they appeared in the route.
/// </summary>
public sealed record MarkCopyRepairedRequest(string? Id, string? CopyId);
