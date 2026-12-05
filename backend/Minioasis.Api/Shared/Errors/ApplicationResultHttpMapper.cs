using Minioasis.Application.Shared.Results;

namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// The one mapper from a use case's result to HTTP (AR-004). A server failure is logged with its internal code,
/// its operation, and the trace identifier of the response (ER-007).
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

        if (result.IsSuccess)
        {
            return Results.Json(toBody(result.Value), statusCode: successStatus);
        }

        if (!result.Error.Definition.IsClientVisible)
        {
            LogServerFailure(result.Error.Definition.Code, result.Error.Operation, ProblemResponseFactory.TraceIdOf(context));
        }

        return problems.Create(result.Error, context);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Application failure {ErrorCode} in {Operation}. TraceId: {TraceId}")]
    private partial void LogServerFailure(string errorCode, string operation, string traceId);
}
