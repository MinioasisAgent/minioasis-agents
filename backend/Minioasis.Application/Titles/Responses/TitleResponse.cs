namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title and its copies (brief 013, rule 8; brief 027; brief 032, part 3). A field of the record is null, and a
/// list empty, when the record holds no value in the place where add title writes it.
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

    public ListValueResponse? Publisher
    {
        get; init;
    }

    public ListValueResponse? Series
    {
        get; init;
    }

    public string? Subject
    {
        get; init;
    }

    /// <summary>The languages, in the record's order.</summary>
    public IReadOnlyList<LanguageResponse> Languages { get; init; } = [];

    /// <summary>The tags, in the record's order.</summary>
    public IReadOnlyList<ListValueResponse> Tags { get; init; } = [];

    public string? Binding
    {
        get; init;
    }

    /// <summary>The day the library system added the title, or null when it holds none (brief 034, decision 4).</summary>
    public DateOnly? DateAdded
    {
        get; init;
    }

    /// <summary>The time of the title's last change, at the library system's offset from UTC (brief 027, rule 4).</summary>
    public DateTimeOffset? LastModified
    {
        get; init;
    }

    /// <summary>The sum of the copies' checkouts (brief 027, rule 3).</summary>
    public int CheckoutCount
    {
        get; init;
    }

    /// <summary>The latest last checkout of the copies, or null when none has one (brief 027, rule 3).</summary>
    public DateOnly? LastCheckout
    {
        get; init;
    }

    /// <summary>Every copy, ordered by its number, lowest first.</summary>
    public required IReadOnlyList<CopyResponse> Copies
    {
        get; init;
    }
}
