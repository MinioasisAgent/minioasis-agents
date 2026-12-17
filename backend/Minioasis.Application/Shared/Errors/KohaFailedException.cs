namespace Minioasis.Application.Shared.Errors;

/// <summary>
/// Koha failed: it refused the backend's sign-in, its answer could not be used, or it could not be reached in time.
/// Every gateway that calls Koha reports these three failures with this exception, and with no other (CD-005). Api
/// answers it with the masked response of its <see cref="Failure"/> and logs it (ER-006, ER-007). A use case catches it
/// only where a failure of a later step does not fail the request.
/// </summary>
/// <remarks>
/// The message may name the Koha operation and Koha's HTTP status. It never holds a token, a secret, or patron personal
/// data (ER-008).
/// </remarks>
public sealed class KohaFailedException : Exception
{
    public KohaFailedException(ApplicationErrorDefinition failure, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(failure);
        if (failure != KohaErrorDefinitions.AuthenticationFailed
            && failure != KohaErrorDefinitions.InvalidResponse
            && failure != KohaErrorDefinitions.Unavailable)
        {
            throw new ArgumentOutOfRangeException(nameof(failure), failure.Code, "The failure must be one of KohaErrorDefinitions.");
        }

        Failure = failure;
    }

    /// <summary>Which of the three failures of <see cref="KohaErrorDefinitions"/> happened.</summary>
    public ApplicationErrorDefinition Failure
    {
        get;
    }
}
