using Minioasis.Application.Shared.Requests;

namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to add a copy: the title's number from the route, and the fields of the body as the client sent them,
/// not yet validated.
/// </summary>
/// <param name="Id">The title's number, exactly as it appeared in the route.</param>
public sealed record AddCopyRequest(string? Id)
{
    /// <summary>The body is not a JSON object, or its content type is not JSON.</summary>
    public bool IsMalformed
    {
        get; init;
    }

    public SubmittedField Barcode { get; init; } = SubmittedField.Absent;

    public SubmittedField ShelfMark { get; init; } = SubmittedField.Absent;

    /// <summary>The number of an entry of the source list, or the value that the copy holds (brief 032, rule 3).</summary>
    public SubmittedField SourceId { get; init; } = SubmittedField.Absent;

    /// <summary>The price of the copy (brief 031, rule 1).</summary>
    public SubmittedNumber Price { get; init; } = SubmittedNumber.Absent;
}
