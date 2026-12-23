namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to put a withdrawn copy back into use (brief 055, <c>putBackCopy</c>): the title's number and the copy's number, exactly as they
/// appeared in the route.
/// </summary>
public sealed record PutBackCopyRequest(string? Id, string? CopyId);
