namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to add a copy: the title's number from the route, and the fields of the body as the client sent them,
/// not yet validated. A field is <c>null</c> when it is missing or null.
/// </summary>
/// <param name="Id">The title's number, exactly as it appeared in the route.</param>
public sealed record AddCopyRequest(string? Id)
{
    public string? Barcode
    {
        get; init;
    }

    public string? ShelfMark
    {
        get; init;
    }

    /// <summary>The number of an entry of the source list, or the value that the copy holds (brief 032, rule 3).</summary>
    public string? SourceId
    {
        get; init;
    }

    /// <summary>The price of the copy (brief 031, rule 1).</summary>
    public decimal? Price
    {
        get; init;
    }
}
