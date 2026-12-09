namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to get a title: its number, exactly as it appeared in the route.
/// </summary>
public sealed record GetTitleRequest(string? Id);
