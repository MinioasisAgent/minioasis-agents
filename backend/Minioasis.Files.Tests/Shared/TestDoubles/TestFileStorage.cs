using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Files;
using Minioasis.Files.Shared.Storage;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// The file layer alone, in its own bucket, so that its tests do not depend on covers or portraits (TS-002). Each
/// method only makes the protected method of <see cref="FileStorage"/> callable.
/// </summary>
internal sealed class TestFileStorage(IAmazonS3 client, TimeProvider timeProvider, ILogger logger)
    : FileStorage(client, BucketName, timeProvider, logger)
{
    public const string BucketName = "files-test";

    public Task<FileWriteOutcome> PutFileAsync(
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken) =>
        PutAsync(key, content, contentType, cancellationToken);

    public Task<ReadFileGatewayResult> GetFileAsync(string key, CancellationToken cancellationToken) =>
        GetAsync(key, cancellationToken);

    public Task<FileWriteOutcome> DeleteFileAsync(string key, CancellationToken cancellationToken) =>
        DeleteAsync(key, cancellationToken);
}
