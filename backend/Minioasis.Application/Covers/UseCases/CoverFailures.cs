using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;

namespace Minioasis.Application.Covers.UseCases;

/// <summary>
/// The one translation from a storage outcome to an error definition, shared by the three cover use cases.
/// </summary>
internal static class CoverFailures
{
    public static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public static ApplicationErrorDefinition For(FileWriteOutcome outcome) => outcome switch
    {
        FileWriteOutcome.AuthenticationFailed => CoverErrorDefinitions.StorageAuthenticationFailed,
        FileWriteOutcome.Unavailable => CoverErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };

    public static ApplicationErrorDefinition For(FileReadOutcome outcome) => outcome switch
    {
        FileReadOutcome.NotFound => CoverErrorDefinitions.NotFound,
        FileReadOutcome.AuthenticationFailed => CoverErrorDefinitions.StorageAuthenticationFailed,
        FileReadOutcome.Unavailable => CoverErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
