using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Errors;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.Responses;
using System.Globalization;

namespace Minioasis.Application.TelegramLinks.UseCases;

/// <summary>
/// Lists one page of the Telegram links (<c>searchTelegramLinks</c>, brief 062, part 3). When the text can be a card
/// number, its patron is found first. The page of links is read next, and then the patrons of that page with one read.
/// The two reads of patrons are those of the history. When a read fails, nothing is returned in part.
/// </summary>
public sealed class SearchTelegramLinksUseCase(
    ITelegramLinkGateway links,
    IHistoryGateway patrons,
    LibraryCalendar calendar) : IUseCase<SearchTelegramLinksRequest, TelegramLinkPageResponse>
{
    /// <summary>The most characters that <c>text</c> may hold (the contract's <c>TelegramLinkSearch</c>).</summary>
    private const int MaximumTextLength = 30;

    public async Task<ApplicationResult<TelegramLinkPageResponse>> ExecuteAsync(
        SearchTelegramLinksRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Page is not { } pageNumber
            || request.PageSize is not { } pageSize
            || request.Text is { Length: > MaximumTextLength })
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (!ListPage.TryCreate(pageNumber, pageSize, out var page))
        {
            return Failure(TelegramLinkErrorDefinitions.InvalidPage);
        }

        // Rule 2: ASCII digits with an optional minus sign in front, or nothing, which means every link.
        var text = request.Text?.Trim() ?? string.Empty;
        var digits = text.StartsWith('-') ? text[1..] : text;
        if (!digits.All(char.IsAsciiDigit) || (digits.Length == 0 && text.Length > 0))
        {
            return Failure(TelegramLinkErrorDefinitions.InvalidSearch);
        }

        var filter = text.Length == 0 ? null : await FilterAsync(text, cancellationToken);
        if (await links.ListAsync(filter, page, cancellationToken) is not { } found)
        {
            return Failure(TelegramLinkErrorDefinitions.DatabaseUnavailable);
        }

        var numbers = found.Entries.Select(link => link.PatronNumber).Distinct().ToList();
        var people = numbers.Count == 0
            ? []
            : (await patrons.ReadPatronsAsync(numbers, cancellationToken)).ToDictionary(patron => patron.Number);
        return ApplicationResult<TelegramLinkPageResponse>.Success(new TelegramLinkPageResponse(
            found.Total,
            [.. found.Entries.Select(link => ToResponse(link, people.GetValueOrDefault(link.PatronNumber)))]));
    }

    /// <summary>
    /// What a number finds (rule 3): the link whose chat ID equals it, when it fits one, and the links of the patron who
    /// has it as card number, without leading zeros. A number with a minus sign is compared with chat IDs only.
    /// </summary>
    private async Task<TelegramLinkFilter> FilterAsync(string number, CancellationToken cancellationToken)
    {
        long? chatId = long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : null;
        var cardNumber = number.StartsWith('-') ? string.Empty : number.TrimStart('0');
        return new TelegramLinkFilter(
            chatId,
            cardNumber.Length == 0 ? null : await patrons.FindPatronAsync(cardNumber, cancellationToken));
    }

    private TelegramLinkResponse ToResponse(TelegramLink link, HistoryPerson? patron) =>
        new(
            link.ChatId.ToString(CultureInfo.InvariantCulture),
            patron is null
                ? null
                : new TelegramLinkPatronResponse(patron.Number.ToString(CultureInfo.InvariantCulture), patron.CardNumber, patron.Name),
            link.Reminder,
            calendar.InLibraryTime(link.RegisteredAt));

    private static ApplicationResult<TelegramLinkPageResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TelegramLinkPageResponse>.Failure(new ApplicationError(definition, new Dictionary<string, string>()));
}
