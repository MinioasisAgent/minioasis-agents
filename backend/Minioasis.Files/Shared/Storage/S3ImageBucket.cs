using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Minioasis.Files.Shared.Options;
using System.Net;

namespace Minioasis.Files.Shared.Storage;

/// <summary>
/// One bucket of WebP images in the storage, over S3. It stores, reads, and deletes an object by its key, creates the
/// bucket when it is missing, and translates the storage's answers in one place (brief 012, part 3 and rules 3 and 4;
/// brief 018, rules 3 and 4; AR-007, ER-010). The cover adapter and the portrait adapter each use one, for their own
/// bucket and keys.
/// </summary>
/// <remarks>
/// Every S3 exception stays in this class. Each S3 request has its own deadline of ten seconds. The log names the
/// bucket, the storage's status, and its error code, never a credential, an object key, or the bytes of an image
/// (ER-008). The adapter that creates this class owns the S3 client and disposes of it.
/// </remarks>
internal sealed partial class S3ImageBucket(IAmazonS3 client, string bucketName, TimeProvider timeProvider, ILogger logger)
{
    public const string ImageContentType = "image/webp";

    private const string NoSuchBucket = "NoSuchBucket";
    private const string NoSuchKey = "NoSuchKey";

    /// <summary>
    /// Stores <paramref name="content"/> under <paramref name="key"/> with the content type <c>image/webp</c>, which
    /// replaces an earlier object. When the bucket does not exist yet, creates it and stores the object again.
    /// </summary>
    public async Task<StorageCallOutcome> PutAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                await PutObjectAsync(key, content, cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
            {
                await CreateBucketAsync(cancellationToken);
                await PutObjectAsync(key, content, cancellationToken);
            }

            return StorageCallOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return Translate(exception, "store");
        }
    }

    /// <summary>
    /// Reads the bytes of the object under <paramref name="key"/>. A missing object and a missing bucket are both
    /// <see cref="StorageCallOutcome.NotFound"/>. The bytes are empty unless the outcome is a success.
    /// </summary>
    public async Task<(StorageCallOutcome Outcome, byte[] Content)> GetAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var content = await WithDeadlineAsync(
                async token =>
                {
                    using var response = await client.GetObjectAsync(bucketName, key, token);
                    using var buffer = new MemoryStream();
                    await response.ResponseStream.CopyToAsync(buffer, token);
                    return buffer.ToArray();
                },
                cancellationToken);
            return (StorageCallOutcome.Succeeded, content);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode is NoSuchKey or NoSuchBucket)
        {
            return (StorageCallOutcome.NotFound, []);
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return (Translate(exception, "read"), []);
        }
    }

    /// <summary>
    /// Deletes the object under <paramref name="key"/>. A missing object already counts as deleted in S3, and a
    /// missing bucket counts as deleted here.
    /// </summary>
    public async Task<StorageCallOutcome> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await WithDeadlineAsync(
                token => client.DeleteObjectAsync(bucketName, key, token),
                cancellationToken);
            return StorageCallOutcome.Succeeded;
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
        {
            return StorageCallOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return Translate(exception, "delete");
        }
    }

    /// <summary>
    /// Creates the bucket. "Bucket already exists" counts as success, because another request may have created it
    /// first (brief 012, rule 3).
    /// </summary>
    public async Task CreateBucketAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WithDeadlineAsync(
                token => client.PutBucketAsync(new PutBucketRequest { BucketName = bucketName }, token),
                cancellationToken);
        }
        catch (AmazonS3Exception exception)
            when (exception.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
        }
    }

    private Task PutObjectAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        WithDeadlineAsync(
            token => client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = bucketName,
                    Key = key,
                    ContentType = ImageContentType,
                    InputStream = new MemoryStream(content.ToArray(), writable: false),
                },
                token),
            cancellationToken);

    /// <summary>
    /// Runs one storage call under the deadline. When the deadline expires, throws <see cref="TimeoutException"/>: a
    /// storage failure. When the caller cancels, whatever failed is reported as <see cref="OperationCanceledException"/>
    /// (ER-009).
    /// </summary>
    private async Task<T> WithDeadlineAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(StorageOptions.Deadline, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            return await call(linked.Token);
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The caller cancelled the storage call.", exception, cancellationToken);
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested)
        {
            throw new TimeoutException("The storage call did not finish within its deadline.", exception);
        }
    }

    /// <summary>
    /// The failures that the storage and the network can cause. Anything else is a defect and is left to the
    /// unhandled-exception handler, and the caller's cancellation travels up unchanged.
    /// </summary>
    private static bool IsStorageFailure(Exception exception, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && exception is AmazonServiceException
            or AmazonClientException
            or HttpRequestException
            or IOException
            or TimeoutException
            or OperationCanceledException;

    /// <summary>
    /// The translation table of brief 012, part 3, which brief 018 reuses: a rejection of the credentials is an
    /// authentication failure; any other error answer, a timeout, and a lost connection make the storage unavailable.
    /// </summary>
    private StorageCallOutcome Translate(Exception exception, string operation)
    {
        var status = (exception as AmazonServiceException)?.StatusCode;
        var outcome = status == HttpStatusCode.Forbidden
            ? StorageCallOutcome.AuthenticationFailed
            : StorageCallOutcome.Unavailable;
        LogFailure(
            operation,
            bucketName,
            outcome,
            status is null ? null : (int)status,
            (exception as AmazonServiceException)?.ErrorCode,
            exception.GetType().Name,
            (exception as HttpRequestException)?.HttpRequestError);
        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The storage call to {Operation} an image in the bucket {Bucket} failed: {Failure}, " +
            "status {StatusCode}, error code {ErrorCode}, exception {ExceptionType}, connection error {HttpRequestError}.")]
    private partial void LogFailure(
        string operation,
        string bucket,
        StorageCallOutcome failure,
        int? statusCode,
        string? errorCode,
        string exceptionType,
        HttpRequestError? httpRequestError);
}
