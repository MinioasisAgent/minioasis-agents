using Microsoft.AspNetCore.Diagnostics;

namespace Minioasis.Api.Shared.Errors;

internal static class ApiErrorContractExtensions
{
    /// <summary>Registers the components of the API error contract.</summary>
    public static IServiceCollection AddApiErrorContract(this IServiceCollection services)
    {
        services.AddSingleton(_ => ErrorMessageCatalog.LoadEmbedded());
        services.AddSingleton<ProblemResponseFactory>();
        services.AddSingleton<ApplicationResultHttpMapper>();
        services.AddSingleton<UnhandledExceptionHandler>();
        services.AddSingleton<RoutingFailureHandler>();
        return services;
    }

    /// <summary>Adds the exception handler and the shape for routing failures.</summary>
    public static WebApplication UseApiErrorContract(this WebApplication app)
    {
        var exceptionHandler = app.Services.GetRequiredService<UnhandledExceptionHandler>();
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = exceptionHandler.HandleAsync,
            SuppressDiagnosticsCallback = context =>
                context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlerDelegate,
        });

        var routingFailureHandler = app.Services.GetRequiredService<RoutingFailureHandler>();
        app.UseStatusCodePages(context => routingFailureHandler.HandleAsync(context.HttpContext));
        return app;
    }
}
