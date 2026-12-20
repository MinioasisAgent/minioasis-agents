namespace Minioasis.Api.Shared.Errors;

/// <summary>
/// Gives the framework's empty 404 (no route matches) and 405 (the route exists, not for this method) the one
/// error shape. The <c>Allow</c> header that the framework set is kept. The framework's empty 415 (a route that takes
/// a JSON body was sent another content type) is answered with <c>invalid_request</c> and the status 400, as every
/// other body that is not a JSON object is. The other errors of HTTP itself always come with their body, and two of
/// them share the status 403.
/// </summary>
internal sealed class RoutingFailureHandler(ProblemResponseFactory problems)
{
    private static readonly HttpErrorDefinition[] RoutingFailures =
        [HttpErrorDefinitions.NotFound, HttpErrorDefinitions.MethodNotAllowed];

    public async Task HandleAsync(HttpContext context)
    {
        if (context.Response.StatusCode == StatusCodes.Status415UnsupportedMediaType)
        {
            await problems.CreateInvalidRequest(context).ExecuteAsync(context); // return 400 Bad Request
            return;
        }

        var error = RoutingFailures.FirstOrDefault(error => error.Status == context.Response.StatusCode);

        if (error is not null)
        {
            await problems.Create(error, context).ExecuteAsync(context);
        }
    }
}
