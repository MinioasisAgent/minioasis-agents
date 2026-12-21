namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The fields of the advanced title search as the client sent them, each a string or <c>null</c>, not yet validated
/// (brief 025, part 3, brief 032, part 3, brief 048, part 3, and brief 050, part 3, <c>TitleAdvancedSearch</c>).
/// </summary>
public sealed record TitleAdvancedSearchRequest
{
    public string? Title
    {
        get; init;
    }

    public string? Author
    {
        get; init;
    }

    public string? Isbn
    {
        get; init;
    }

    public string? Issn
    {
        get; init;
    }

    public string? Publisher
    {
        get; init;
    }

    public string? Series
    {
        get; init;
    }

    public string? Tag
    {
        get; init;
    }

    public string? LanguageId
    {
        get; init;
    }

    public string? MaterialTypeId
    {
        get; init;
    }

    public string? DateAddedFrom
    {
        get; init;
    }

    public string? DateAddedTo
    {
        get; init;
    }

    public string? CopyBarcode
    {
        get; init;
    }

    public string? CopyShelfMark
    {
        get; init;
    }

    public string? CopySource
    {
        get; init;
    }

    public string? CopyStatus
    {
        get; init;
    }
}
