namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The four bindings that a title may have (brief 013, rule 5), written as the library system stores them.
/// </summary>
public static class TitleBinding
{
    public static IReadOnlyList<string> All { get; } = ["paperback", "hardcover", "thread-bound", "spiral"];
}
