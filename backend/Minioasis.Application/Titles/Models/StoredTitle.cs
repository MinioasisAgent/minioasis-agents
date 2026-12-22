namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a title as the library system holds them, each read from the place where add title writes it
/// (brief 013, rule 8; brief 032, part 3). A field is null, and a list empty, when the record holds no value there.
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

    /// <summary>The first <c>022 $a</c>, as the record holds it (brief 048, rule 4).</summary>
    public string? Issn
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

    /// <summary>The value of <c>264 $b</c>: the number of a publisher, or a name saved before brief 032.</summary>
    public string? Publisher
    {
        get; init;
    }

    /// <summary>The value of <c>490 $a</c>: the number of a series.</summary>
    public string? Series
    {
        get; init;
    }

    public string? Subject
    {
        get; init;
    }

    /// <summary>The <c>$a</c> subfields of the first <c>041</c> field, in the record's order (brief 032, rule 4).</summary>
    public IReadOnlyList<string> LanguageIds { get; init; } = [];

    /// <summary>The <c>$a</c> subfield of each <c>690</c> field, in the record's order (brief 032, rule 4).</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Binding
    {
        get; init;
    }
}
