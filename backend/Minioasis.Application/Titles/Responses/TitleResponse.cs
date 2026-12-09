namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title and its copies (brief 013, rule 8). A field is null when the record holds no value in the place where add
/// title writes it.
/// </summary>
public sealed record TitleResponse
{
    public required string Id
    {
        get; init;
    }

    public string? Title
    {
        get; init;
    }

    public MaterialTypeResponse? MaterialType
    {
        get; init;
    }

    public string? Isbn
    {
        get; init;
    }

    public string? ClassMark
    {
        get; init;
    }

    public string? Author
    {
        get; init;
    }

    public string? Publisher
    {
        get; init;
    }

    public string? Subject
    {
        get; init;
    }

    public LanguageResponse? Language
    {
        get; init;
    }

    public string? Binding
    {
        get; init;
    }

    /// <summary>Every copy, ordered by its number, lowest first.</summary>
    public required IReadOnlyList<CopyResponse> Copies
    {
        get; init;
    }
}
