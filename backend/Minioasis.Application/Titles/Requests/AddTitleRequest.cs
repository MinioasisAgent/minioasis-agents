using Minioasis.Application.Shared.Requests;

namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to add title: the fields of the form as the client sent them, not yet validated. A request whose body
/// could not be read as a JSON object is <see cref="Malformed"/>.
/// </summary>
public sealed record AddTitleRequest
{
    /// <summary>The body is not a JSON object, or its content type is not JSON.</summary>
    public static AddTitleRequest Malformed { get; } = new() { IsMalformed = true };

    public bool IsMalformed
    {
        get; init;
    }

    public SubmittedField Title { get; init; } = SubmittedField.Absent;

    public SubmittedField MaterialTypeId { get; init; } = SubmittedField.Absent;

    public SubmittedField Isbn { get; init; } = SubmittedField.Absent;

    /// <summary>
    /// Whether the book has no ISBN (brief 032, rule 1), or <c>null</c> when the property is missing, null, or not a
    /// boolean, which the contract does not allow.
    /// </summary>
    public bool? NoIsbn
    {
        get; init;
    }

    public SubmittedField ClassMark { get; init; } = SubmittedField.Absent;

    public SubmittedField Author { get; init; } = SubmittedField.Absent;

    public SubmittedField PublisherId { get; init; } = SubmittedField.Absent;

    public SubmittedField SeriesId { get; init; } = SubmittedField.Absent;

    public SubmittedField Subject { get; init; } = SubmittedField.Absent;

    public SubmittedTextList LanguageIds { get; init; } = SubmittedTextList.Absent;

    public SubmittedTextList TagIds { get; init; } = SubmittedTextList.Absent;

    public SubmittedField Binding { get; init; } = SubmittedField.Absent;
}
