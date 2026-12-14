namespace Minioasis.Application.Shared.Files;

/// <summary>
/// What can happen when a gateway stores or deletes one file in Minioasis's own storage.
/// </summary>
public enum FileWriteOutcome
{
    /// <summary>The file was stored or deleted. Deleting a file that does not exist also succeeds.</summary>
    Succeeded = 1,

    /// <summary>The storage rejected the backend's credentials.</summary>
    AuthenticationFailed,

    /// <summary>The storage returned another error, did not answer within the deadline, or could not be reached.</summary>
    Unavailable,
}
