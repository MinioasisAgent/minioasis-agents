using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Covers.UseCases;

/// <summary>
/// The one translation from a storage outcome to an error definition, shared by the three cover use cases.
/// </summary>
internal static class CoverFailures
{
    public static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public static ApplicationErrorDefinition For(CoverWriteOutcome outcome) => outcome switch
    {
        CoverWriteOutcome.AuthenticationFailed => CoverErrorDefinitions.StorageAuthenticationFailed,
        CoverWriteOutcome.Unavailable => CoverErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };

    public static ApplicationErrorDefinition For(CoverReadOutcome outcome) => outcome switch
    {
        CoverReadOutcome.NotFound => CoverErrorDefinitions.NotFound,
        CoverReadOutcome.AuthenticationFailed => CoverErrorDefinitions.StorageAuthenticationFailed,
        CoverReadOutcome.Unavailable => CoverErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
