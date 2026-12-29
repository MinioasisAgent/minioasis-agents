namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The title of one copy, as the library system describes it (brief 059, rule 3).
/// </summary>
/// <param name="Id">The title's number.</param>
/// <param name="Title">The title's name, or <c>null</c> when the library system holds none.</param>
public sealed record TitleOfCopy(TitleId Id, string? Title);
