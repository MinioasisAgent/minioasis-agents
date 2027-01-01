using Minioasis.Api.Shared.Errors;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.UseCases;

namespace Minioasis.Api.TelegramLinks.Endpoints;

/// <summary>
/// The routes of brief 062, part 3.
/// </summary>
internal static class TelegramLinkEndpoints
{
    public static IEndpointRouteBuilder MapTelegramLinkEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/telegram-links/search", SearchTelegramLinksAsync);
        endpoints.MapDelete("/api/v1/telegram-links/{chatId}", DeleteTelegramLinkAsync);
        return endpoints;
    }

    private static async Task<IResult> SearchTelegramLinksAsync(
        SearchTelegramLinksRequest request,
        SearchTelegramLinksUseCase useCase,
        ApplicationResultHttpMapper mapper,
        HttpContext context,
        CancellationToken cancellationToken) =>
        mapper.Map(await useCase.ExecuteAsync(request, cancellationToken), context);

    /// <summary>
    /// Writes the log line of a removal (rule 7) here and not in the use case, because Application has no logger.
    /// </summary>
    private static async Task<IResult> DeleteTelegramLinkAsync(
        string chatId,
        DeleteTelegramLinkUseCase useCase,
        ApplicationResultHttpMapper mapper,
        ILogger<DeleteTelegramLinkUseCase> logger,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new DeleteTelegramLinkRequest(chatId), cancellationToken);
        if (result.Value is { } removed)
        {
            if (removed.CardNumber is null)
            {
                logger.LogInformation(
                    "Staff removed the link of Telegram chat {ChatId}, patron {PatronNumber}.",
                    removed.ChatId,
                    removed.PatronNumber);
            }
            else
            {
                logger.LogInformation(
                    "Staff removed the link of Telegram chat {ChatId}, patron {PatronNumber}, card {CardNumber}.",
                    removed.ChatId,
                    removed.PatronNumber,
                    removed.CardNumber);
            }
        }

        return mapper.MapNoContent(result, context);
    }
}
