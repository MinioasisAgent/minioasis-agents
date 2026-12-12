namespace Minioasis.Application.Shared.Errors;

/// <summary>
/// The one definition of an error: a stable code and a category (ER-002).
/// </summary>
public sealed record ApplicationErrorDefinition(string Code, ApplicationErrorCategory Category)
{
    /// <summary>
    /// The name of a second message for the same code, or <c>null</c> for the code's own message. A brief may give one
    /// code more than one detail, such as <c>patrons.invalid_search</c> for a text that is too long and for dates in the
    /// wrong order (brief 025, part 3). Each such definition has its own message, under <see cref="MessageKey"/>.
    /// </summary>
    public string? Variant
    {
        get; init;
    }

    /// <summary>
    /// The name of the definition's message in the message file: the code, or the code, <c>#</c>, and the variant.
    /// </summary>
    public string MessageKey => Variant is null ? Code : $"{Code}#{Variant}";

    /// <summary>
    /// True when the client can act on the error, so that it has a public code and a message (ER-003).
    /// Every other error is a server failure and is masked (ER-006).
    /// </summary>
    public bool IsClientVisible => Category
        is ApplicationErrorCategory.Validation
        or ApplicationErrorCategory.NotFound
        or ApplicationErrorCategory.Conflict;
}
