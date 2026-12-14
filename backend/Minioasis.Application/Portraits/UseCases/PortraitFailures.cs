using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;

namespace Minioasis.Application.Portraits.UseCases;

/// <summary>
/// The one translation from a storage outcome to an error definition, shared by the three portrait use cases.
/// </summary>
internal static class PortraitFailures
{
    public static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public static ApplicationErrorDefinition For(FileWriteOutcome outcome) => outcome switch
    {
        FileWriteOutcome.AuthenticationFailed => PortraitErrorDefinitions.StorageAuthenticationFailed,
        FileWriteOutcome.Unavailable => PortraitErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };

    public static ApplicationErrorDefinition For(FileReadOutcome outcome) => outcome switch
    {
        FileReadOutcome.NotFound => PortraitErrorDefinitions.NotFound,
        FileReadOutcome.AuthenticationFailed => PortraitErrorDefinitions.StorageAuthenticationFailed,
        FileReadOutcome.Unavailable => PortraitErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
