using Minioasis.Application.History.Abstractions;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Errors;
using Minioasis.Application.TelegramLinks.Outcomes;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.Responses;
using System.Globalization;

namespace Minioasis.Application.TelegramLinks.UseCases;

/// <summary>
/// Removes the link of one Telegram chat (<c>deleteTelegramLink</c>, brief 062, part 3), and then reads the patron's card
/// number for the log line of the removal (rule 7).
/// </summary>
public sealed class DeleteTelegramLinkUseCase(
    ITelegramLinkGateway links,
    IHistoryGateway patrons) : IUseCase<DeleteTelegramLinkRequest, TelegramLinkDeletedResponse>
{
    public async Task<ApplicationResult<TelegramLinkDeletedResponse>> ExecuteAsync(
        DeleteTelegramLinkRequest request,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(request.ChatId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var chatId))
        {
            return Failure(TelegramLinkErrorDefinitions.InvalidIdentifier);
        }

        var removal = await links.RemoveAsync(chatId, cancellationToken);
        return removal.Outcome switch
        {
            RemoveTelegramLinkOutcome.Removed => ApplicationResult<TelegramLinkDeletedResponse>.Success(
                new TelegramLinkDeletedResponse(chatId, removal.PatronNumber!.Value, await CardNumberAsync(removal.PatronNumber.Value))),
            RemoveTelegramLinkOutcome.NotFound => Failure(TelegramLinkErrorDefinitions.NotFound),
            RemoveTelegramLinkOutcome.Unavailable => Failure(TelegramLinkErrorDefinitions.DatabaseUnavailable),
            _ => throw new InvalidOperationException($"No such outcome: {removal.Outcome}."),
        };
    }

    /// <summary>
    /// The patron's card number, or <c>null</c> when the library system fails or holds no such patron. The link is
    /// already gone, so a failure does not fail the request, and the read goes on when the caller abandons the request:
    /// otherwise the removal would have no log line.
    /// </summary>
    private async Task<string?> CardNumberAsync(int patronNumber)
    {
        try
        {
            return (await patrons.ReadPatronsAsync([patronNumber], CancellationToken.None)).FirstOrDefault()?.CardNumber;
        }
        catch (KohaFailedException)
        {
            return null;
        }
    }

    private static ApplicationResult<TelegramLinkDeletedResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TelegramLinkDeletedResponse>.Failure(new ApplicationError(definition, new Dictionary<string, string>()));
}
