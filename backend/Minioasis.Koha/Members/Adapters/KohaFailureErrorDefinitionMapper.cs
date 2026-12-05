using Minioasis.Application.Shared.Errors;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Converts a <see cref="KohaFailure"/> into the error definition whose internal code the log names (brief 001;
/// ER-002).
/// </summary>
internal static class KohaFailureErrorDefinitionMapper
{
    public static ApplicationErrorDefinition ToErrorDefinition(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        KohaFailure.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => KohaErrorDefinitions.InvalidResponse,
    };
}
