namespace Minioasis.Files.Shared.Storage;

/// <summary>
/// What can happen in one call of <see cref="S3ImageBucket"/>. Each adapter translates it into its feature's outcome.
/// </summary>
internal enum StorageCallOutcome
{
    /// <summary>The object was stored, read, or deleted.</summary>
    Succeeded = 1,

    /// <summary>A read found neither the object nor the bucket. Only a read ends this way.</summary>
    NotFound,

    /// <summary>The storage rejected the backend's credentials.</summary>
    AuthenticationFailed,

    /// <summary>The storage returned another error, did not answer within the deadline, or could not be reached.</summary>
    Unavailable,
}
