namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to withdraw a copy (brief 055, <c>withdrawCopy</c>): the title's number and the copy's number, exactly as they
/// appeared in the route.
/// </summary>
public sealed record WithdrawCopyRequest(string? Id, string? CopyId);
