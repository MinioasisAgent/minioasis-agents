using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Files;
using Minioasis.Files.Shared.Options;
using System.Net;

namespace Minioasis.Files.Shared.Storage;

/// <summary>
/// One bucket of files in the storage, over S3. It stores, reads, and deletes an object by its key, creates the bucket
/// when it is missing, and translates the storage's answers into file outcomes in one place (brief 012, part 3 and
/// rules 3 and 4; brief 018, rules 3 and 4; AR-007, ER-010). It knows the bucket, the key, the content type, and the
/// bytes of a file, and nothing about what the file holds; <see cref="ImageStorage{TOwnerId}"/> builds on it.
/// </summary>
/// <remarks>
/// Every S3 exception stays in this class. Each S3 request has its own deadline of ten seconds. The log names the
/// bucket, the storage's status, and its error code, never a credential, an object key, or the bytes of a file
/// (ER-008). This class owns the S3 client that it receives and disposes of it.
/// </remarks>
internal abstract partial class FileStorage(IAmazonS3 client, string bucketName, TimeProvider timeProvider, ILogger logger)
    : IDisposable
{
    private const string NoSuchBucket = "NoSuchBucket";
    private const string NoSuchKey = "NoSuchKey";

    /// <summary>
    /// Creates the bucket. "Bucket already exists" counts as success, because another request may have created it
    /// first (brief 012, rule 3).
    /// </summary>
    internal async Task CreateBucketAsync(CancellationToken cancellationToken)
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

    public void Dispose() => client.Dispose();

    /// <summary>
    /// Stores <paramref name="content"/> under <paramref name="key"/> with <paramref name="contentType"/>, which
    /// replaces an earlier object. When the bucket does not exist yet, creates it and stores the object again.
    /// </summary>
    protected async Task<FileWriteOutcome> PutAsync(
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                await PutObjectAsync(key, content, contentType, cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
            {
                await CreateBucketAsync(cancellationToken);
                await PutObjectAsync(key, content, contentType, cancellationToken);
            }

            return FileWriteOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return Translate(exception, "store", FileWriteOutcome.AuthenticationFailed, FileWriteOutcome.Unavailable);
        }
    }

    /// <summary>
    /// Reads the bytes of the object under <paramref name="key"/>. A missing object and a missing bucket are both
    /// <see cref="FileReadOutcome.NotFound"/>.
    /// </summary>
    protected async Task<ReadFileGatewayResult> GetAsync(string key, CancellationToken cancellationToken)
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
            return ReadFileGatewayResult.Found(content);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode is NoSuchKey or NoSuchBucket)
        {
            return ReadFileGatewayResult.Failed(FileReadOutcome.NotFound);
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return ReadFileGatewayResult.Failed(
                Translate(exception, "read", FileReadOutcome.AuthenticationFailed, FileReadOutcome.Unavailable));
        }
    }

    /// <summary>
    /// Deletes the object under <paramref name="key"/>. A missing object already counts as deleted in S3, and a
    /// missing bucket counts as deleted here.
    /// </summary>
    protected async Task<FileWriteOutcome> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await WithDeadlineAsync(
                token => client.DeleteObjectAsync(bucketName, key, token),
                cancellationToken);
            return FileWriteOutcome.Succeeded;
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
        {
            return FileWriteOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return Translate(exception, "delete", FileWriteOutcome.AuthenticationFailed, FileWriteOutcome.Unavailable);
        }
    }

    private Task PutObjectAsync(
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken) =>
        WithDeadlineAsync(
            token => client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = bucketName,
                    Key = key,
                    ContentType = contentType,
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
    /// The caller names the two outcomes of its own kind, a write outcome or a read outcome.
    /// </summary>
    private TOutcome Translate<TOutcome>(
        Exception exception,
        string operation,
        TOutcome authenticationFailed,
        TOutcome unavailable)
        where TOutcome : struct, Enum
    {
        var status = (exception as AmazonServiceException)?.StatusCode;
        var outcome = status == HttpStatusCode.Forbidden ? authenticationFailed : unavailable;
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

    // Every file that the storage holds today is an image, and the log keeps the wording it has always had.
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The storage call to {Operation} an image in the bucket {Bucket} failed: {Failure}, " +
            "status {StatusCode}, error code {ErrorCode}, exception {ExceptionType}, connection error {HttpRequestError}.")]
    private partial void LogFailure(
        string operation,
        string bucket,
        Enum failure,
        int? statusCode,
        string? errorCode,
        string exceptionType,
        HttpRequestError? httpRequestError);
}
