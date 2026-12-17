using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// The one mapper from a use case's result to HTTP (AR-004). A server failure is logged with its internal code,
/// the route, and the trace identifier of the response (ER-007).
/// </summary>
internal sealed partial class ApplicationResultHttpMapper(
    ProblemResponseFactory problems,
    ILogger<ApplicationResultHttpMapper> logger)
{
    public IResult Map<TResponse>(ApplicationResult<TResponse> result, HttpContext context)
        where TResponse : class =>
        Map(result, context, response => response);

    /// <summary>
    /// Maps a success to <paramref name="successStatus"/> with the body that <paramref name="toBody"/> makes from the
    /// use case's response, for an operation whose contract shape differs from the response, and a failure as
    /// <see cref="Map{TResponse}"/> does.
    /// </summary>
    public IResult Map<TResponse, TBody>(
        ApplicationResult<TResponse> result,
        HttpContext context,
        Func<TResponse, TBody> toBody,
        int successStatus = StatusCodes.Status200OK)
        where TResponse : class
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(toBody);

        return result.IsSuccess
            ? Results.Json(toBody(result.Value), statusCode: successStatus)
            : MapFailure(result.Error, context);
    }

    /// <summary>
    /// Maps a success to 204 without a body, for an operation whose contract answers without one, and a failure as
    /// <see cref="Map{TResponse}"/> does.
    /// </summary>
    public IResult MapNoContent<TResponse>(ApplicationResult<TResponse> result, HttpContext context)
        where TResponse : class
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsSuccess ? Results.NoContent() : MapFailure(result.Error, context);
    }

    /// <summary>
    /// Maps a success to the result that <paramref name="toResult"/> makes from the use case's response, for an
    /// operation whose success is not JSON, such as an image, and a failure as <see cref="Map{TResponse}"/> does.
    /// </summary>
    public IResult MapToResult<TResponse>(
        ApplicationResult<TResponse> result,
        HttpContext context,
        Func<TResponse, IResult> toResult)
        where TResponse : class
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(toResult);

        return result.IsSuccess ? toResult(result.Value) : MapFailure(result.Error, context);
    }

    private IResult MapFailure(ApplicationError error, HttpContext context)
    {
        if (!error.Definition.IsClientVisible)
        {
            LogServerFailure(
                error.Definition.Code,
                ProblemResponseFactory.RouteOf(context.GetEndpoint()),
                ProblemResponseFactory.TraceIdOf(context));
        }

        return problems.Create(error, context);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Application failure {ErrorCode} in {Route}. TraceId: {TraceId}")]
    private partial void LogServerFailure(string errorCode, string route, string traceId);
}
