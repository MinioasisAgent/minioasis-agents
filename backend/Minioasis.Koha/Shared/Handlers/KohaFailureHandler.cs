using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;

namespace Minioasis.Koha.Shared.Handlers;

/// <summary>
/// The outermost handler of the Koha API client, and the one place that turns a failure of the connection into a
/// <see cref="KohaFailedException"/> (CD-006): no token (EX-013) is an authentication failure, and no connection
/// (<see cref="HttpRequestException"/>) or the end of the deadline (<see cref="TimeoutException"/>, EX-011) means that
/// Koha is unavailable. The caller's own cancellation passes through as <see cref="OperationCanceledException"/>
/// (ER-009), because the deadline handler below already reports it so.
/// </summary>
/// <remarks>
/// The cause of a token failure is not attached, because the token provider has logged it, and its chain could hold
/// Koha's answer to the token request (ER-008).
/// </remarks>
internal sealed class KohaFailureHandler(ILogger<KohaFailureHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (KohaAuthenticationException exception)
        {
            throw KohaFailures.Logged(logger, new KohaFailedException(
                KohaErrorDefinitions.AuthenticationFailed,
                $"Koha sign-in failed: {exception.Message}"));
        }
        catch (HttpRequestException exception)
        {
            throw KohaFailures.Logged(logger, new KohaFailedException(
                KohaErrorDefinitions.Unavailable,
                $"Koha could not be reached: {exception.HttpRequestError}.",
                exception));
        }
        catch (TimeoutException exception)
        {
            throw KohaFailures.Logged(logger, new KohaFailedException(
                KohaErrorDefinitions.Unavailable,
                "Koha did not answer within the deadline.",
                exception));
        }
    }
}
