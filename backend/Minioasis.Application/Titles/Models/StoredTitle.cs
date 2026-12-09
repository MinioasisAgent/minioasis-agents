namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a title as the library system holds them, each read from the place where add title writes it
/// (brief 013, rule 8). A field is null when the record holds no value there.
/// </summary>
public sealed record StoredTitle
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

    public string? LanguageId
    {
        get; init;
    }

    public string? Binding
    {
        get; init;
    }
}
