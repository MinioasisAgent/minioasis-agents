namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title and its copies (brief 013, rule 8; brief 027). A field of the record is null when the record holds no
/// value in the place where add title writes it.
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
