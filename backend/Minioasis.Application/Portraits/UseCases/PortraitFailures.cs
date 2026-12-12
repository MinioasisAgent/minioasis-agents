using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Portraits.UseCases;

/// <summary>
/// The one translation from a storage outcome to an error definition, shared by the three portrait use cases.
/// </summary>
internal static class PortraitFailures
{
    public static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public static ApplicationErrorDefinition For(PortraitWriteOutcome outcome) => outcome switch
    {
        PortraitWriteOutcome.AuthenticationFailed => PortraitErrorDefinitions.StorageAuthenticationFailed,
        PortraitWriteOutcome.Unavailable => PortraitErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };

    public static ApplicationErrorDefinition For(PortraitReadOutcome outcome) => outcome switch
    {
        PortraitReadOutcome.NotFound => PortraitErrorDefinitions.NotFound,
        PortraitReadOutcome.AuthenticationFailed => PortraitErrorDefinitions.StorageAuthenticationFailed,
        PortraitReadOutcome.Unavailable => PortraitErrorDefinitions.StorageUnavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
