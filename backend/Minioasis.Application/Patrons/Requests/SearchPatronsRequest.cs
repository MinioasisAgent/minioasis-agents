namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to search patrons: the text, the page number, the page size, and the advanced search as the client sent
/// them, not yet validated (brief 006, part 3; brief 016, part 3; brief 025, part 3). The text is <c>null</c> when the
/// body could not be read as a JSON object whose <c>text</c> is a string, whose <c>page</c> and <c>pageSize</c> are
/// whole numbers, and whose <c>advanced</c>, when present, is <c>null</c> or an object of the contract's fields, each a
/// string or <c>null</c>. <see cref="Advanced"/> is <c>null</c> when <c>advanced</c> is missing or <c>null</c>.
/// </summary>
public sealed record SearchPatronsRequest(string? Text, int Page, int PageSize, PatronAdvancedSearchRequest? Advanced = null)
{
    /// <summary>A body that is not a JSON object, or that misses a field or holds one of the wrong type.</summary>
    public static SearchPatronsRequest Malformed { get; } = new(null, 0, 0);
}
