using Microsoft.AspNetCore.Diagnostics;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// Answers an exception that no endpoint handled with the masked response, and logs it with the trace identifier of
/// the response (ER-006, ER-007). A <see cref="KohaFailedException"/> is answered with the status of its failure, 500,
/// 502, or 503 (ER-004), and logged with the failure's internal code and the route; every other exception is answered
/// with 500. The exception handler middleware does not call it when the caller abandoned the request (ER-009).
/// </summary>
internal sealed partial class UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger)
{
    public async Task HandleAsync(HttpContext context)
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var exception = feature?.Error;
        var traceId = ProblemResponseFactory.TraceIdOf(context);

        int status;
        if (exception is KohaFailedException kohaFailure)
        {
            var route = (feature?.Endpoint as RouteEndpoint)?.RoutePattern.RawText ?? "no route";
            LogKohaFailure(kohaFailure, kohaFailure.Failure.Code, route, traceId);
            status = ProblemResponseFactory.StatusFor(kohaFailure.Failure.Category);
        }
        else
        {
            LogUnhandled(exception, SystemErrorDefinitions.Unexpected.Code, traceId);
            status = StatusCodes.Status500InternalServerError;
        }

        await ProblemResponseFactory.CreateMasked(status, context).ExecuteAsync(context);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Application failure {ErrorCode} in {Operation}. TraceId: {TraceId}")]
    private partial void LogKohaFailure(Exception exception, string errorCode, string operation, string traceId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled failure {ErrorCode}. TraceId: {TraceId}")]
    private partial void LogUnhandled(Exception? exception, string errorCode, string traceId);
}
