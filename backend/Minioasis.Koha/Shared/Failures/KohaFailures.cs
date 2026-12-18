using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Koha.Shared.Failures;

/// <summary>
/// Makes the <see cref="KohaFailedException"/> of an answer that an adapter cannot use, and logs it where it happens, so
/// that a failure which a use case catches, because it does not fail the request, is still logged (brief 029, rule 9;
/// brief 030, rule 5). <see cref="Handlers.KohaFailureHandler"/> does the same for a failure of the connection.
/// </summary>
internal static class KohaFailures
{
    /// <summary>
    /// Koha answered <paramref name="operation"/> with a status that the adapter does not use. The status decides the
    /// failure (<see cref="ToFailure"/>). <paramref name="kohaErrorCode"/> must already be filtered, so
    /// that it holds only a code of Koha and no text of the request.
    /// </summary>
    public static KohaFailedException Status(ILogger logger, string operation, int status, string? kohaErrorCode = null) =>
        Logged(logger, new KohaFailedException(
            ToFailure(status),
            kohaErrorCode is null
                ? $"Koha {operation} answered with status {status}."
                : $"Koha {operation} answered with status {status} and error_code {kohaErrorCode}."));

    /// <summary>Koha answered <paramref name="operation"/> with a status that the adapter uses, but the answer cannot be used.</summary>
    public static KohaFailedException InvalidAnswer(ILogger logger, string operation, int status) =>
        Logged(logger, new KohaFailedException(
            KohaErrorDefinitions.InvalidResponse,
            $"Koha {operation} answered with status {status}, but the answer cannot be used."));

    /// <summary>Logs <paramref name="failure"/> as a warning, with its internal code, and returns it.</summary>
    public static KohaFailedException Logged(ILogger logger, KohaFailedException failure)
    {
        logger.LogWarning("Koha failure {ErrorCode}: {Reason}", failure.Failure.Code, failure.Message);
        return failure;
    }

    /// <summary>
    /// Converts a status of Koha that is not a usable answer into one of the failures of
    /// <see cref="KohaErrorDefinitions"/> (brief 003, part 3): 401 and 403 are an authentication failure, 429 and every
    /// 5xx mean that Koha is unavailable, and every other status is an invalid response.
    /// </summary>
    public static ApplicationErrorDefinition ToFailure(int status) => status switch
    {
        401 or 403 => KohaErrorDefinitions.AuthenticationFailed,
        429 or (>= 500 and <= 599) => KohaErrorDefinitions.Unavailable,
        _ => KohaErrorDefinitions.InvalidResponse,
    };
}
