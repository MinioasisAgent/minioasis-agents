using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Shared.Options;
using System.Net;

namespace Minioasis.Files.Covers.Adapters;

/// <summary>
/// Stores, reads, and deletes the images of a cover in the bucket <c>catalogue</c> of the storage, over S3, and
/// translates the storage's answers into outcomes in one place (brief 012, rules 3 and 4; AR-007, ER-010).
/// </summary>
/// <remarks>
/// Every S3 type and exception stays in this class. Each S3 request has its own deadline of ten seconds. The log names
/// the storage's status and error code, never a credential or the bytes of a photo (ER-008).
/// </remarks>
internal sealed partial class S3CoverStorageAdapter(
    IAmazonS3 client,
    TimeProvider timeProvider,
    ILogger<S3CoverStorageAdapter> logger) : ICoverStorageGateway, IDisposable
{
    public const string BucketName = "catalogue";
    public const string ImageContentType = "image/webp";

    private const string NoSuchBucket = "NoSuchBucket";
    private const string NoSuchKey = "NoSuchKey";

    /// <summary>The key of one image, such as <c>cover/42-standard.webp</c> (rule 3).</summary>
    public static string KeyOf(TitleId titleId, CoverSize size)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        var name = size switch
        {
            CoverSize.Standard => "standard",
            CoverSize.Thumbnail => "thumbnail",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not a cover size."),
        };
        return $"cover/{titleId}-{name}.webp";
    }

    /// <summary>
    /// Stores the image under its key with the content type <c>image/webp</c>, which replaces an earlier image. When
    /// the bucket does not exist yet, creates it and stores the image again (rule 3).
    /// </summary>
    public async Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);

        try
        {
            try
            {
                await PutAsync(titleId, image, cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
            {
                await CreateBucketAsync(cancellationToken);
                await PutAsync(titleId, image, cancellationToken);
            }

            return CoverWriteOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return ToWriteOutcome(Translate(exception, "store"));
        }
    }

    /// <summary>
    /// Reads the image's bytes. A missing image and a missing bucket are both "not found" (rule 4).
    /// </summary>
    public async Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        try
        {
            var content = await WithDeadlineAsync(
                async token =>
                {
                    using var response = await client.GetObjectAsync(BucketName, KeyOf(titleId, size), token);
                    using var buffer = new MemoryStream();
                    await response.ResponseStream.CopyToAsync(buffer, token);
                    return buffer.ToArray();
                },
                cancellationToken);
            return ReadCoverGatewayResult.Found(content);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode is NoSuchKey or NoSuchBucket)
        {
            return ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound);
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return ReadCoverGatewayResult.Failed(
                Translate(exception, "read") == Failure.AuthenticationFailed
                    ? CoverReadOutcome.AuthenticationFailed
                    : CoverReadOutcome.Unavailable);
        }
    }

    /// <summary>
    /// Deletes the image. A missing image already counts as deleted in S3, and a missing bucket counts as deleted
    /// here (rule 4).
    /// </summary>
    public async Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        try
        {
            await WithDeadlineAsync(
                token => client.DeleteObjectAsync(BucketName, KeyOf(titleId, size), token),
                cancellationToken);
            return CoverWriteOutcome.Succeeded;
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchBucket)
        {
            return CoverWriteOutcome.Succeeded;
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            return ToWriteOutcome(Translate(exception, "delete"));
        }
    }

    /// <summary>
    /// Creates the bucket. "Bucket already exists" counts as success, because another request may have created it
    /// first (rule 3).
    /// </summary>
    internal async Task CreateBucketAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WithDeadlineAsync(
                token => client.PutBucketAsync(new PutBucketRequest { BucketName = BucketName }, token),
                cancellationToken);
        }
        catch (AmazonS3Exception exception)
            when (exception.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
        }
    }

    public void Dispose() => client.Dispose();

    private Task PutAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken) =>
        WithDeadlineAsync(
            token => client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = BucketName,
                    Key = KeyOf(titleId, image.Size),
                    ContentType = ImageContentType,
                    InputStream = new MemoryStream(image.Content.ToArray(), writable: false),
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
    /// The translation table of brief 012, part 3: a rejection of the credentials is an authentication failure; any
    /// other error answer, a timeout, and a lost connection make the storage unavailable.
    /// </summary>
    private Failure Translate(Exception exception, string operation)
    {
        var status = (exception as AmazonServiceException)?.StatusCode;
        var failure = status == HttpStatusCode.Forbidden ? Failure.AuthenticationFailed : Failure.Unavailable;
        LogFailure(
            operation,
            failure,
            status is null ? null : (int)status,
            (exception as AmazonServiceException)?.ErrorCode,
            exception.GetType().Name,
            (exception as HttpRequestException)?.HttpRequestError);
        return failure;
    }

    private static CoverWriteOutcome ToWriteOutcome(Failure failure) =>
        failure == Failure.AuthenticationFailed ? CoverWriteOutcome.AuthenticationFailed : CoverWriteOutcome.Unavailable;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The storage call to {Operation} a cover image failed: {Failure}, status {StatusCode}, " +
            "error code {ErrorCode}, exception {ExceptionType}, connection error {HttpRequestError}.")]
    private partial void LogFailure(
        string operation,
        Failure failure,
        int? statusCode,
        string? errorCode,
        string exceptionType,
        HttpRequestError? httpRequestError);

    private enum Failure
    {
        AuthenticationFailed = 1,
        Unavailable,
    }
}
