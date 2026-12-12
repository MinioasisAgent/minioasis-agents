using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Portraits.Errors;

/// <summary>
/// The errors of the portrait routes (brief 018, part 3). The two storage failures are logged only, never shown to a
/// client: Api masks them (ER-006).
/// </summary>
[ErrorDefinitions]
public static class PortraitErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("portraits.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("portraits.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPhoto =
        new("portraits.invalid_photo", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("portraits.not_found", ApplicationErrorCategory.NotFound);

    /// <summary>The storage rejected the backend's credentials: answered as a masked 500.</summary>
    public static readonly ApplicationErrorDefinition StorageAuthenticationFailed =
        new("portraits.storage_authentication_failed", ApplicationErrorCategory.DependencyAuthenticationFailed);

    /// <summary>The storage returned an error, timed out, or could not be reached: answered as a masked 503.</summary>
    public static readonly ApplicationErrorDefinition StorageUnavailable =
        new("portraits.storage_unavailable", ApplicationErrorCategory.DependencyUnavailable);
}
