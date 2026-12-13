namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// The value that a title or a copy holds in the place of a list (the contract's <c>ListValue</c>, brief 032, rule 5):
/// for an entry of the place's own list, its number, its name, and <c>true</c>; for any other value, the value twice
/// and <c>false</c>.
/// </summary>
public sealed record ListValueResponse(string Id, string Name, bool InList);
