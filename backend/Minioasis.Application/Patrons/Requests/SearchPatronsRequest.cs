namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to search patrons: the text as the client sent it, not yet validated (brief 006, part 3). The text is
/// <c>null</c> when the body could not be read as a JSON object whose <c>text</c> is a string.
/// </summary>
public sealed record SearchPatronsRequest(string? Text)
{
    /// <summary>A body that is not a JSON object, or whose <c>text</c> is missing or not a string.</summary>
    public static SearchPatronsRequest Malformed { get; } = new((string?)null);
}
