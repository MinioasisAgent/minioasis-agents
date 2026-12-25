namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to add title: the fields of the form as the client sent them, not yet validated. A field is <c>null</c>
/// when it is missing or null.
/// </summary>
public sealed record AddTitleRequest
{
    public string? Title
    {
        get; init;
    }

    public string? MaterialTypeId
    {
        get; init;
    }

    public string? Isbn
    {
        get; init;
    }

    /// <summary>Whether the book has no ISBN (brief 032, rule 1). The contract requires it.</summary>
    public bool? NoIsbn
    {
        get; init;
    }

    public string? Issn
    {
        get; init;
    }

    public string? ClassMark
    {
        get; init;
    }

    /// <summary>Whether the title has no author (brief 032, rule 7). The contract requires it.</summary>
    public bool? NoAuthor
    {
        get; init;
    }

    public string? Author
    {
        get; init;
    }

    public string? PublisherId
    {
        get; init;
    }

    public string? SeriesId
    {
        get; init;
    }

    public string? Subject
    {
        get; init;
    }

    public IReadOnlyList<string?>? LanguageIds
    {
        get; init;
    }

    public IReadOnlyList<string?>? TagIds
    {
        get; init;
    }

    public string? Binding
    {
        get; init;
    }
}
