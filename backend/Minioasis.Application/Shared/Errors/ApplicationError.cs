namespace Minioasis.Application.Shared.Errors;

/// <summary>
/// One occurrence of an error: its definition and the values for the placeholders of its message.
/// </summary>
public sealed record ApplicationError(
    ApplicationErrorDefinition Definition,
    IReadOnlyDictionary<string, string> Metadata);
