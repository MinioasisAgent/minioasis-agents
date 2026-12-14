namespace Minioasis.Application.Shared.Files;

/// <summary>
/// What can happen when a gateway reads one file from Minioasis's own storage.
/// </summary>
public enum FileReadOutcome
{
    /// <summary>The file was read.</summary>
    Found = 1,

    /// <summary>The storage holds no such file.</summary>
    NotFound,

    /// <summary>The storage rejected the backend's credentials.</summary>
    AuthenticationFailed,

    /// <summary>The storage returned another error, did not answer within the deadline, or could not be reached.</summary>
    Unavailable,
}
