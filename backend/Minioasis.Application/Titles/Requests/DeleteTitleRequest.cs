namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to remove a title: its number, exactly as it appeared in the route.
/// </summary>
public sealed record DeleteTitleRequest(string? Id);
