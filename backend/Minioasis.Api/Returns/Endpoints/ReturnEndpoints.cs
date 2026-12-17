using Minioasis.Api.Returns.Bodies;
using Minioasis.Api.Returns.Requests;
using Minioasis.Api.Shared.Errors;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.UseCases;

namespace Minioasis.Api.Returns.Endpoints;

internal static partial class ReturnEndpoints
{
    public static IEndpointRouteBuilder MapReturnEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/returns", ListRecentReturnsAsync);
        endpoints.MapPost("/api/v1/returns", ReturnBookAsync);
        return endpoints;
    }

    /// <summary>
    /// Lists one page of the recent returns. The query parameters reach Application as text, which decides whether
    /// they are whole numbers in range (brief 016, part 3, rule 6; CD-002). A parameter that occurs more than once is
    /// passed on joined with commas, so it is not a whole number.
    /// </summary>
    private static async Task<IResult> ListRecentReturnsAsync(
        ListRecentReturnsUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = new ListRecentReturnsRequest(context.Request.Query["page"], context.Request.Query["pageSize"]);
        return mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context, response => response);
    }

    /// <summary>
    /// Returns the book. When Koha found a reservation and did not set the book aside, the answer carries the request's
    /// trace identifier, and the log holds Koha's cause under the same identifier (brief 008, part 3, rule 4; ER-007).
    /// </summary>
    private static async Task<IResult> ReturnBookAsync(
        ReturnBookUseCase useCase,
        ApplicationResultHttpMapper mapper,
        ILoggerFactory loggerFactory,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var request = await JsonReturnBookRequestMapper.ReadAsync(context.Request, cancellationToken);
        var result = await useCase.ExecuteAsync(request, cancellationToken);
        var traceId = ProblemResponseFactory.TraceIdOf(context);
        if (result.IsSuccess && result.Value.Reservation is { SetAside: false } reservation)
        {
            LogReservationNotSetAside(
                loggerFactory.CreateLogger(typeof(ReturnEndpoints)),
                ReturnErrorDefinitions.ReservationNotSetAside.Code,
                ProblemResponseFactory.RouteOf(context.GetEndpoint()),
                result.Value.Barcode,
                reservation.Cause,
                traceId);
        }

        return mapper.Map(result, context, response => BookReturnBody.From(response, traceId));
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Application failure {ErrorCode} in {Route}: the book with barcode {Barcode} is returned, and " +
            "Koha did not set it aside for its reservation ({KohaCause}). TraceId: {TraceId}")]
    private static partial void LogReservationNotSetAside(
        ILogger logger,
        string errorCode,
        string route,
        string barcode,
        string? kohaCause,
        string traceId);
}
