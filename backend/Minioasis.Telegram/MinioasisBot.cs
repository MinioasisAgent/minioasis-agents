using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace Minioasis.Telegram;

/// <summary>
/// The patrons' Telegram bot (brief 038): the commands, their texts, the daily reminders, and the formatting. It fetches
/// messages by long polling and answers each one in turn. It calls only the use cases of Minioasis.Application, each
/// resolved in a scope of its own update or reminder run, so every library rule stays there. The rules about Telegram
/// itself are here: the registration check (rule 1), the patron a chat acts for (rule 3), and who receives each
/// reminder (step 11).
/// </summary>
internal sealed class MinioasisBot(
    ITelegramBotClient bot,
    TelegramChatStore chats,
    IServiceScopeFactory scopes,
    LibraryCalendar calendar,
    TimeProvider timeProvider,
    int reminderDays,
    ILogger<MinioasisBot> logger) : BackgroundService
{
    internal const string Help =
        "<b>Members</b>\n"
        + "/register : register this chat (first time)\n"
        + "/due : my loans\n"
        + "/renew : renew my loans\n"
        + "/reservation : my reservations\n"
        + "/settings : my reminder setting\n"
        + "\n"
        + "<b>Everyone</b>\n"
        + "/search &lt;words&gt; : search books by title or author\n"
        + "/publisher &lt;words&gt; : search books by publisher";

    internal const string RegisterHelp =
        "Send your card number and your mobile number in this form:\n"
        + "reg#&lt;card number&gt;#&lt;mobile&gt;\n"
        + "\n"
        + "For example: reg#0415#0124444333";

    internal const string MemberNotFound = "Member not found. Send /register first.";
    internal const string AlreadyRegistered = "Already registered.";
    internal const string RegistrationSuccessful = "Registration successful.";
    internal const string RegistrationFailed = "Registration failed: no member found with this card number and mobile.";
    internal const string RegistrationNotSaved = "Registration failed. Please try again later.";
    internal const string Unavailable = "The library system is not available. Please try again later.";
    internal const string ContactLibrary = "Please contact the library.";
    internal const string NoLoans = "You have no loans.";
    internal const string NoReservation = "You have no reservation.";
    internal const string CheckLoans = "Check your loans: /due";
    internal const string SearchHelp = "Send /search or /publisher followed by words, for example: /search little prince";
    internal const string NoBookFound = "No book found.";
    internal const string SearchAgain = "Please search again.";
    internal const string Reserved = "Reserved. /reservation";
    internal const string ReminderOn = "Reminder ON";
    internal const string ReminderOff = "Reminder OFF";

    internal const string LoanReminderNote =
        "Reminder: books not yet due can be renewed with /renew. Overdue books cannot be renewed; please return them to "
        + "the library.";

    /// <summary>The titles on one page of a search (step 7).</summary>
    private const int SearchPageSize = 5;

    /// <summary>The page size of the lists that the reminders read in full.</summary>
    private const int ReminderPageSize = 100;

    /// <summary>The hour of the daily reminders, at the library's local time (step 11).</summary>
    private const int ReminderHour = 21;

    /// <summary>The days before the expiry date on which the membership reminder is sent (step 11).</summary>
    private static readonly int[] ExpiryReminderDays = [14, 7];

    /// <summary>The words for Koha's copy status codes, as the staff screens show them; another code is shown as it is.</summary>
    private static readonly Dictionary<string, string> CopyStatusWords = new(StringComparer.Ordinal)
    {
        ["available"] = "Available",
        ["checked_out"] = "Checked out",
        ["local_use"] = "Local use",
        ["in_transit"] = "In transit",
        ["lost"] = "Lost",
        ["withdrawn"] = "Withdrawn",
        ["damaged"] = "Damaged",
        ["not_for_loan"] = "Not for loan",
        ["on_hold"] = "Reserved",
        ["recalled"] = "Recalled",
        ["restricted"] = "Restricted",
    };

    /// <summary>
    /// Each chat's last search, kept in memory only, so that a page button needs to carry only its page number (step 7).
    /// </summary>
    private readonly ConcurrentDictionary<long, LastSearch> searches = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await chats.CreateAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The Telegram bot cannot open its SQLite file and does not start.");
            return;
        }

        logger.LogInformation("The Telegram bot started.");
        await Task.WhenAll(PollAsync(stoppingToken), RemindDailyAsync(stoppingToken));
    }

    /// <summary>Fetches the messages with getUpdates and handles each in turn, until the backend stops.</summary>
    private async Task PollAsync(CancellationToken cancellationToken)
    {
        int? offset = null;
        while (!cancellationToken.IsCancellationRequested)
        {
            Update[] updates;
            try
            {
                updates = await bot.GetUpdates(
                    offset,
                    timeout: 30,
                    allowedUpdates: [UpdateType.Message, UpdateType.CallbackQuery],
                    cancellationToken: cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The Telegram bot could not fetch messages; it tries again in 5 seconds.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), timeProvider, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                continue;
            }

            foreach (var update in updates)
            {
                offset = update.Id + 1;
                await HandleUpdateAsync(update, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Handles one message or button press. An unexpected failure is logged, the patron receives the text of step 12,
    /// and the bot goes on with the next update.
    /// </summary>
    internal async Task HandleUpdateAsync(Update update, CancellationToken cancellationToken)
    {
        try
        {
            if (update.Message is { Text: { } text } message)
            {
                await HandleMessageAsync(message.Chat.Id, text.Trim(), cancellationToken);
            }
            else if (update.CallbackQuery is { Data: { } data, Message: { } buttonMessage } query)
            {
                try
                {
                    await bot.AnswerCallbackQuery(query.Id, cancellationToken: cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(exception, "Telegram did not accept the answer to a button press.");
                }

                await HandleButtonAsync(buttonMessage.Chat.Id, buttonMessage.Id, data, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "The Telegram bot failed to handle update {UpdateId}.", update.Id);
            if ((update.Message?.Chat ?? update.CallbackQuery?.Message?.Chat) is { } chat)
            {
                await SendAsync(chat.Id, Unavailable, null, cancellationToken);
            }
        }
    }

    private async Task HandleMessageAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        var command = CommandOf(text);
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var chat = await chats.FindAsync(chatId, cancellationToken);
        string? cardNumber = null;
        string outcome;
        switch (command)
        {
            case "/start" or "/help" or "other":
                outcome = await ReplyAsync(chatId, Help, "answered", cancellationToken);
                break;
            case "/register":
                outcome = chat is null
                    ? await ReplyAsync(chatId, RegisterHelp, "answered", cancellationToken)
                    : await ReplyAsync(chatId, AlreadyRegistered, "already_registered", cancellationToken);
                break;
            case "reg#":
                (outcome, cardNumber) = await RegisterAsync(services, chatId, chat, text, cancellationToken);
                break;
            case "/search" or "/publisher":
                outcome = await SearchAsync(services, chatId, command == "/publisher", text[command.Length..].Trim(), cancellationToken);
                break;
            default:
                if (chat is null)
                {
                    outcome = await ReplyAsync(chatId, MemberNotFound, "not_registered", cancellationToken);
                    break;
                }

                // The patron is read for its card number, which the log and /due show (part 3, "Logging").
                var patron = await ReadPatronAsync(services, chat.PatronId, cancellationToken);
                cardNumber = patron.Found is { } found ? CardNumber(found.CardNumber) : null;
                outcome = command switch
                {
                    "/due" => patron.Found is not null
                        ? await DueAsync(services, chatId, chat.PatronId, patron.Found, cancellationToken)
                        : await ReplyAsync(chatId, patron.FailureText!, patron.FailureCode!, cancellationToken),
                    "/renew" => await RenewAsync(services, chatId, chat.PatronId, cancellationToken),
                    "/reservation" => await ReservationsAsync(services, chatId, chat.PatronId, cancellationToken),
                    "/settings" => await ReplyAsync(
                        chatId,
                        $"Daily loan reminder: {(chat.Reminder ? "ON" : "OFF")}\n"
                            + "\n"
                            + "/reminder_on : switch the reminder on\n"
                            + "/reminder_off : switch the reminder off",
                        "answered",
                        cancellationToken),
                    _ => await SetReminderAsync(chatId, command == "/reminder_on", cancellationToken),
                };
                break;
        }

        logger.LogInformation(
            "Telegram command {Command} from chat {ChatId}, card {CardNumber}: {Outcome}",
            command,
            chatId,
            cardNumber,
            outcome);
    }

    private async Task HandleButtonAsync(long chatId, int messageId, string data, CancellationToken cancellationToken)
    {
        var separator = data.IndexOf(':', StringComparison.Ordinal);
        var button = separator < 0 ? data : data[..separator];
        var value = separator < 0 ? string.Empty : data[(separator + 1)..];
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        string? cardNumber = null;
        string outcome;
        switch (button)
        {
            case "page":
                outcome = await TurnPageAsync(services, chatId, messageId, value, cancellationToken);
                break;
            case "title":
                outcome = await ShowTitleAsync(services, chatId, value, cancellationToken);
                break;
            case "reserve":
                var chat = await chats.FindAsync(chatId, cancellationToken);
                if (chat is null)
                {
                    outcome = await ReplyAsync(chatId, MemberNotFound, "not_registered", cancellationToken);
                    break;
                }

                var patron = await ReadPatronAsync(services, chat.PatronId, cancellationToken);
                cardNumber = patron.Found is { } found ? CardNumber(found.CardNumber) : null;
                outcome = await ReserveAsync(services, chatId, chat.PatronId, value, cancellationToken);
                break;
            default:
                outcome = "unknown_button";
                break;
        }

        logger.LogInformation(
            "Telegram button {Command} from chat {ChatId}, card {CardNumber}: {Outcome}",
            button,
            chatId,
            cardNumber,
            outcome);
    }

    /// <summary>
    /// Registers the chat by rule 1: the patron with exactly the given card number, compared as numbers, whose mobile
    /// has exactly the digits of the given mobile. A registered chat keeps its link (rule 2).
    /// </summary>
    private async Task<(string Outcome, string? CardNumber)> RegisterAsync(
        IServiceProvider services,
        long chatId,
        TelegramChatStore.Chat? chat,
        string text,
        CancellationToken cancellationToken)
    {
        if (chat is not null)
        {
            return (await ReplyAsync(chatId, AlreadyRegistered, "already_registered", cancellationToken), null);
        }

        var parts = text.Split('#');
        if (parts.Length != 3 || NumberOf(parts[1]) is not { } cardNumber)
        {
            return (await ReplyAsync(chatId, RegistrationFailed, "registration_failed", cancellationToken), null);
        }

        ApplicationResult<PatronSearchResponse> search;
        try
        {
            search = await services.GetRequiredService<SearchPatronsUseCase>().ExecuteAsync(
                new SearchPatronsRequest(string.Empty, 1, 10, new PatronAdvancedSearchRequest { CardNumber = cardNumber }),
                cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return (await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken), null);
        }

        if (!search.IsSuccess)
        {
            return (await ReplyAsync(chatId, RegistrationFailed, Code(search.Error), cancellationToken), null);
        }

        var shown = CardNumber(cardNumber);
        var mobileDigits = Digits(parts[2]);
        var patron = search.Value.Patrons.FirstOrDefault(found => NumberOf(found.CardNumber) is { } patronCard
            && patronCard == cardNumber
            && mobileDigits.Length > 0
            && Digits(found.Mobile ?? string.Empty) == mobileDigits);
        if (patron is null || !int.TryParse(patron.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var patronId))
        {
            return (await ReplyAsync(chatId, RegistrationFailed, "registration_failed", cancellationToken), shown);
        }

        try
        {
            await chats.AddAsync(chatId, patronId, timeProvider.GetUtcNow(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The Telegram bot could not save the link of chat {ChatId}.", chatId);
            return (await ReplyAsync(chatId, RegistrationNotSaved, "not_saved", cancellationToken), shown);
        }

        return (await ReplyAsync(chatId, RegistrationSuccessful, "registered", cancellationToken), shown);
    }

    /// <summary>
    /// Reads the patron linked to a chat. When the read fails, Koha's own failure included, it returns the text and the
    /// outcome that /due answers; the other commands go on without the patron.
    /// </summary>
    private static async Task<(GetPatronResponse? Found, string? FailureText, string? FailureCode)> ReadPatronAsync(
        IServiceProvider services,
        int patronId,
        CancellationToken cancellationToken)
    {
        try
        {
            var patron = await services.GetRequiredService<GetPatronUseCase>()
                .ExecuteAsync(new GetPatronRequest(Id(patronId)), cancellationToken);
            return patron.IsSuccess
                ? (patron.Value, null, null)
                : (null, PatronText(Code(patron.Error)), Code(patron.Error));
        }
        catch (KohaFailedException exception)
        {
            return (null, Unavailable, exception.Failure.Code);
        }
    }

    private async Task<string> DueAsync(
        IServiceProvider services,
        long chatId,
        int patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        ApplicationResult<PatronLoansResponse> loans;
        try
        {
            loans = await services.GetRequiredService<ListPatronLoansUseCase>()
                .ExecuteAsync(new ListPatronLoansRequest(Id(patronId)), cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken);
        }

        if (!loans.IsSuccess)
        {
            return await ReplyAsync(chatId, PatronText(Code(loans.Error)), Code(loans.Error), cancellationToken);
        }

        var text = new StringBuilder();
        if (loans.Value.Loans.Count == 0)
        {
            text.Append(NoLoans).Append('\n');
        }

        for (var index = 0; index < loans.Value.Loans.Count; index++)
        {
            var loan = loans.Value.Loans[index];
            text.Append(CultureInfo.InvariantCulture, $"{index + 1}. <b>{Escape(loan.Title)}</b>\n")
                .Append(CultureInfo.InvariantCulture, $"    Due: {Date(loan.DueDate)}, renewals: {loan.Renewals}")
                .Append(loan.Overdue ? " (overdue)\n" : "\n");
        }

        text.Append('\n')
            .Append(CultureInfo.InvariantCulture, $"Card: {Escape(CardNumber(patron.CardNumber))}\n")
            .Append(CultureInfo.InvariantCulture, $"Membership expires: {Escape(patron.ExpiryDate)}\n")
            .Append(CultureInfo.InvariantCulture, $"Today: {Date(calendar.Today())}");
        return await ReplyAsync(chatId, text.ToString(), "listed", cancellationToken);
    }

    /// <summary>
    /// Renews each loan by its own call (part 5, "Renew"). When Koha cannot be reached, it stops, and the patron sees
    /// which loans were renewed.
    /// </summary>
    private async Task<string> RenewAsync(IServiceProvider services, long chatId, int patronId, CancellationToken cancellationToken)
    {
        ApplicationResult<PatronLoansResponse> loans;
        try
        {
            loans = await services.GetRequiredService<ListPatronLoansUseCase>()
                .ExecuteAsync(new ListPatronLoansRequest(Id(patronId)), cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken);
        }

        if (!loans.IsSuccess)
        {
            return await ReplyAsync(chatId, PatronText(Code(loans.Error)), Code(loans.Error), cancellationToken);
        }

        if (loans.Value.Loans.Count == 0)
        {
            return await ReplyAsync(chatId, NoLoans, "no_loans", cancellationToken);
        }

        var renewal = services.GetRequiredService<RenewLoanUseCase>();
        var text = new StringBuilder();
        var renewed = 0;
        foreach (var loan in loans.Value.Loans)
        {
            ApplicationResult<LoanResponse> result;
            try
            {
                result = await renewal.ExecuteAsync(new RenewLoanRequest(Id(patronId), loan.ItemId), cancellationToken);
            }
            catch (KohaFailedException)
            {
                text.Append(Unavailable).Append('\n');
                break;
            }

            text.Append(CultureInfo.InvariantCulture, $"<b>{Escape(loan.Title)}</b>: ");
            if (result.IsSuccess)
            {
                renewed++;
                text.Append(CultureInfo.InvariantCulture, $"renewed, due {Date(result.Value.DueDate)}\n");
            }
            else
            {
                text.Append(CultureInfo.InvariantCulture, $"not renewed: {PatronText(Code(result.Error))}\n");
            }
        }

        text.Append(CheckLoans);
        return await ReplyAsync(
            chatId,
            text.ToString(),
            string.Create(CultureInfo.InvariantCulture, $"renewed {renewed} of {loans.Value.Loans.Count}"),
            cancellationToken);
    }

    private async Task<string> ReservationsAsync(IServiceProvider services, long chatId, int patronId, CancellationToken cancellationToken)
    {
        ApplicationResult<PatronReservationsResponse> reservations;
        try
        {
            reservations = await services.GetRequiredService<ListPatronReservationsUseCase>()
                .ExecuteAsync(new ListPatronReservationsRequest(Id(patronId)), cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken);
        }

        if (!reservations.IsSuccess)
        {
            return await ReplyAsync(chatId, PatronText(Code(reservations.Error)), Code(reservations.Error), cancellationToken);
        }

        if (reservations.Value.Reservations.Count == 0)
        {
            return await ReplyAsync(chatId, NoReservation, "listed", cancellationToken);
        }

        var text = new StringBuilder();
        for (var index = 0; index < reservations.Value.Reservations.Count; index++)
        {
            var reservation = reservations.Value.Reservations[index];
            text.Append(CultureInfo.InvariantCulture, $"{index + 1}. <b>{Escape(reservation.Title)}</b>\n")
                .Append(CultureInfo.InvariantCulture, $"    Reserved: {Date(reservation.ReservedOn)}\n")
                .Append(CultureInfo.InvariantCulture, $"    {State(reservation)}\n");
        }

        return await ReplyAsync(chatId, text.ToString().TrimEnd(), "listed", cancellationToken);
    }

    /// <summary>
    /// The state line of a reservation (step 6). A queued reservation shows its place and no date, because it does not
    /// expire. Application gives every queued reservation its place; a book ready for collection whose last day Koha
    /// does not hold shows no date.
    /// </summary>
    private static string State(PatronReservationResponse reservation) =>
        reservation switch
        {
            { State: ReservationStates.Queued } => string.Create(CultureInfo.InvariantCulture, $"Number {reservation.QueuePosition} in the queue"),
            { State: ReservationStates.ReadyForPickup, LastDay: { } lastDay } => $"Ready for collection until {Date(lastDay)}",
            { State: ReservationStates.ReadyForPickup } => "Ready for collection",
            _ => "Being set aside for you",
        };

    private async Task<string> SetReminderAsync(long chatId, bool reminder, CancellationToken cancellationToken)
    {
        await chats.SetReminderAsync(chatId, reminder, cancellationToken);
        return await ReplyAsync(chatId, reminder ? ReminderOn : ReminderOff, reminder ? "reminder_on" : "reminder_off", cancellationToken);
    }

    /// <summary>Answers a search with its first page, and keeps the search words for the page buttons (step 7).</summary>
    private async Task<string> SearchAsync(
        IServiceProvider services,
        long chatId,
        bool byPublisher,
        string words,
        CancellationToken cancellationToken)
    {
        if (words.Length == 0)
        {
            return await ReplyAsync(chatId, SearchHelp, "no_words", cancellationToken);
        }

        var page = await SearchPageAsync(services, byPublisher, words, 1, cancellationToken);
        if (page.Text is null)
        {
            return await ReplyAsync(chatId, page.Failure!, "failed", cancellationToken);
        }

        var sent = await SendAsync(chatId, page.Text, page.Buttons, cancellationToken);
        if (sent is null)
        {
            return "not_sent";
        }

        searches[chatId] = new LastSearch(sent.Id, byPublisher, words);
        return "listed";
    }

    /// <summary>Shows another page of the chat's last search in the same message (step 7).</summary>
    private async Task<string> TurnPageAsync(
        IServiceProvider services,
        long chatId,
        int messageId,
        string value,
        CancellationToken cancellationToken)
    {
        if (!searches.TryGetValue(chatId, out var search)
            || search.MessageId != messageId
            || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number < 1)
        {
            return await ReplyAsync(chatId, SearchAgain, "search_again", cancellationToken);
        }

        var page = await SearchPageAsync(services, search.ByPublisher, search.Words, number, cancellationToken);
        if (page.Text is null)
        {
            return await ReplyAsync(chatId, page.Failure!, "failed", cancellationToken);
        }

        try
        {
            await bot.EditMessageText(chatId, messageId, page.Text, ParseMode.Html, page.Buttons, cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Telegram did not accept a page edit for chat {ChatId}.", chatId);
            return "not_sent";
        }

        return "listed";
    }

    private static async Task<(string? Text, InlineKeyboardMarkup? Buttons, string? Failure)> SearchPageAsync(
        IServiceProvider services,
        bool byPublisher,
        string words,
        int page,
        CancellationToken cancellationToken)
    {
        var request = byPublisher
            ? new SearchTitlesRequest(string.Empty, page, SearchPageSize, new TitleAdvancedSearchRequest { Publisher = words })
            : new SearchTitlesRequest(words, page, SearchPageSize);
        ApplicationResult<TitleSearchResponse> result;
        try
        {
            result = await services.GetRequiredService<SearchTitlesUseCase>().ExecuteAsync(request, cancellationToken);
        }
        catch (KohaFailedException)
        {
            return (null, null, Unavailable);
        }

        if (!result.IsSuccess)
        {
            return (null, null, SearchHelp);
        }

        if (result.Value.Titles.Count == 0)
        {
            return (NoBookFound, null, null);
        }

        var first = (page - 1) * SearchPageSize + 1;
        var text = new StringBuilder();
        var numbers = new List<InlineKeyboardButton>();
        for (var index = 0; index < result.Value.Titles.Count; index++)
        {
            var title = result.Value.Titles[index];
            var number = (first + index).ToString(CultureInfo.InvariantCulture);
            text.Append(CultureInfo.InvariantCulture, $"{number}. <b>{Escape(title.Title)}</b>");
            text.Append(string.IsNullOrEmpty(title.Author) ? "\n" : $", {Escape(title.Author)}\n");
            numbers.Add(InlineKeyboardButton.WithCallbackData(number, "title:" + title.Id));
        }

        var pages = new List<InlineKeyboardButton>();
        if (page > 1)
        {
            pages.Add(InlineKeyboardButton.WithCallbackData("<", "page:" + (page - 1).ToString(CultureInfo.InvariantCulture)));
        }

        if (result.Value.HasMore)
        {
            pages.Add(InlineKeyboardButton.WithCallbackData(">", "page:" + (page + 1).ToString(CultureInfo.InvariantCulture)));
        }

        return (text.ToString().TrimEnd(), new InlineKeyboardMarkup(pages.Count == 0 ? [numbers] : [numbers, pages]), null);
    }

    /// <summary>
    /// Shows one title with its copies, with the standard cover photo when the title has one and Telegram accepts it,
    /// and always with the button "Reserve this book" (step 8).
    /// </summary>
    private async Task<string> ShowTitleAsync(IServiceProvider services, long chatId, string titleId, CancellationToken cancellationToken)
    {
        ApplicationResult<TitleResponse> result;
        try
        {
            result = await services.GetRequiredService<GetTitleUseCase>()
                .ExecuteAsync(new GetTitleRequest(titleId), cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken);
        }

        if (!result.IsSuccess)
        {
            return await ReplyAsync(chatId, SearchAgain, Code(result.Error), cancellationToken);
        }

        var text = TitleText(result.Value);
        var reserve = new InlineKeyboardMarkup(InlineKeyboardButton.WithCallbackData("Reserve this book", "reserve:" + result.Value.Id));
        var cover = await services.GetRequiredService<GetTitleCoverUseCase>()
            .ExecuteAsync(new GetTitleCoverRequest(result.Value.Id, ImageSize.Standard), cancellationToken);
        if (cover.IsSuccess)
        {
            try
            {
                using var photo = new MemoryStream(cover.Value.Content.ToArray());
                await bot.SendPhoto(
                    chatId,
                    InputFile.FromStream(photo, "cover.webp"),
                    text,
                    ParseMode.Html,
                    replyMarkup: reserve,
                    cancellationToken: cancellationToken);
                return "shown_with_cover";
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Telegram did not accept a cover photo for chat {ChatId}; the text is sent alone.", chatId);
            }
        }

        return await SendAsync(chatId, text, reserve, cancellationToken) is null ? "not_sent" : "shown";
    }

    internal static string TitleText(TitleResponse title)
    {
        var text = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"<b>{Escape(title.Title)}</b>\n")
            .Append(CultureInfo.InvariantCulture, $"Author: {Escape(title.Author)}\n")
            .Append(CultureInfo.InvariantCulture, $"Publisher: {Escape(title.Publisher?.Name)}\n")
            .Append("Copies:");
        if (title.Copies.Count == 0)
        {
            text.Append(" none");
        }

        for (var index = 0; index < title.Copies.Count; index++)
        {
            var status = title.Copies[index].Status.Select(code => CopyStatusWords.GetValueOrDefault(code, code));
            text.Append(CultureInfo.InvariantCulture, $"\n{index + 1}. {Escape(string.Join(", ", status))}");
        }

        return text.ToString();
    }

    private async Task<string> ReserveAsync(
        IServiceProvider services,
        long chatId,
        int patronId,
        string titleId,
        CancellationToken cancellationToken)
    {
        ApplicationResult<PlacedReservationResponse> result;
        try
        {
            result = await services.GetRequiredService<PlaceReservationUseCase>()
                .ExecuteAsync(new PlaceReservationRequest(Id(patronId), titleId), cancellationToken);
        }
        catch (KohaFailedException exception)
        {
            return await ReplyAsync(chatId, Unavailable, exception.Failure.Code, cancellationToken);
        }

        if (result.IsSuccess)
        {
            var text = result.Value is { State: ReservationStates.Queued, QueuePosition: { } position }
                ? string.Create(CultureInfo.InvariantCulture, $"Reserved. You are number {position} in the queue. /reservation")
                : Reserved;
            return await ReplyAsync(chatId, text, "reserved", cancellationToken);
        }

        return await ReplyAsync(chatId, "Reservation failed: " + PatronText(Code(result.Error)), Code(result.Error), cancellationToken);
    }

    /// <summary>Waits for 21:00 at the library's local time each day, and sends the reminders (step 11).</summary>
    private async Task RemindDailyAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            try
            {
                await Task.Delay(NextReminderAt(now) - now, timeProvider, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await SendRemindersAsync(calendar.Today(), cancellationToken);
        }
    }

    /// <summary>The next 21:00 at the library's local time after <paramref name="now"/>.</summary>
    internal DateTimeOffset NextReminderAt(DateTimeOffset now)
    {
        var today = calendar.Today();
        var tonight = calendar.StartOf(today).AddHours(ReminderHour);
        return tonight > now ? tonight : calendar.StartOf(today.AddDays(1)).AddHours(ReminderHour);
    }

    /// <summary>
    /// Sends the three reminders of <paramref name="today"/> in order: loans, ready reservations, and memberships that
    /// expire. When Koha fails, the run stops and is logged; the next run is the next day (step 12).
    /// </summary>
    internal async Task SendRemindersAsync(DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            var registered = await chats.ListAsync(cancellationToken);
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            await SendLoanRemindersAsync(services, registered, today, cancellationToken);
            if (!await SendReadyRemindersAsync(services, registered, cancellationToken)
                || !await SendExpiryRemindersAsync(services, registered, today, cancellationToken))
            {
                logger.LogError("The Telegram reminders of {Date} stopped, because a list could not be read.", Date(today));
            }
        }
        catch (KohaFailedException exception)
        {
            logger.LogError(exception, "The Telegram reminders of {Date} stopped, because the library system is not available.", Date(today));
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "The Telegram reminders of {Date} failed.", Date(today));
        }
    }

    /// <summary>
    /// To each chat whose reminder is on, the patron's loans that are overdue or due within the reminder days. The loans
    /// of each patron are read once. A patron whose loans cannot be listed is skipped; a failure of Koha stops the run.
    /// </summary>
    private async Task SendLoanRemindersAsync(
        IServiceProvider services,
        IReadOnlyList<TelegramChatStore.Chat> registered,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var useCase = services.GetRequiredService<ListPatronLoansUseCase>();
        foreach (var patron in registered.Where(chat => chat.Reminder).GroupBy(chat => chat.PatronId))
        {
            var loans = await useCase.ExecuteAsync(new ListPatronLoansRequest(Id(patron.Key)), cancellationToken);
            if (!loans.IsSuccess)
            {
                logger.LogWarning("The loan reminder of patron {PatronId} was not sent: {Outcome}", patron.Key, Code(loans.Error));
                continue;
            }

            // The reminder holds the loans that are overdue or due within the reminder days, and is not sent without one.
            var due = loans.Value.Loans.Where(loan => loan.Overdue || loan.DueDate <= today.AddDays(reminderDays)).ToList();
            if (due.Count == 0)
            {
                continue;
            }

            var text = new StringBuilder();
            for (var index = 0; index < due.Count; index++)
            {
                text.Append(CultureInfo.InvariantCulture, $"{index + 1}. <b>{Escape(due[index].Title)}</b>\n")
                    .Append(CultureInfo.InvariantCulture, $"    Due: {Date(due[index].DueDate)}")
                    .Append(due[index].Overdue ? " (overdue)\n" : "\n");
            }

            var message = text.Append('\n').Append(LoanReminderNote).ToString();
            foreach (var chat in patron)
            {
                await RemindAsync(chat.ChatId, null, "loans", message, cancellationToken);
            }
        }
    }

    /// <summary>To each chat of a patron with a reservation ready for collection, one message for each reservation.</summary>
    private async Task<bool> SendReadyRemindersAsync(
        IServiceProvider services,
        IReadOnlyList<TelegramChatStore.Chat> registered,
        CancellationToken cancellationToken)
    {
        var useCase = services.GetRequiredService<ListReadyReservationsUseCase>();
        var byPatron = ByPatron(registered);
        for (var page = 1; ; page++)
        {
            var result = await useCase.ExecuteAsync(
                new ListReadyReservationsRequest(page.ToString(CultureInfo.InvariantCulture), ReminderPageSize.ToString(CultureInfo.InvariantCulture)),
                cancellationToken);
            if (!result.IsSuccess)
            {
                return false;
            }

            foreach (var reservation in result.Value.Reservations)
            {
                foreach (var chat in ChatsOf(byPatron, reservation.Patron?.Id))
                {
                    var text = $"Your reservation <b>{Escape(reservation.Title)}</b> is ready for collection.";
                    await RemindAsync(chat.ChatId, CardNumber(reservation.Patron!.CardNumber), "ready", text, cancellationToken);
                }
            }

            if (result.Value.Reservations.Count == 0 || page * ReminderPageSize >= result.Value.Total)
            {
                return true;
            }
        }
    }

    /// <summary>To each chat of a patron whose membership expires in exactly 14 or exactly 7 days.</summary>
    private async Task<bool> SendExpiryRemindersAsync(
        IServiceProvider services,
        IReadOnlyList<TelegramChatStore.Chat> registered,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var useCase = services.GetRequiredService<SearchPatronsUseCase>();
        var byPatron = ByPatron(registered);
        foreach (var days in ExpiryReminderDays)
        {
            var date = Date(today.AddDays(days));
            for (var page = 1; ; page++)
            {
                var result = await useCase.ExecuteAsync(
                    new SearchPatronsRequest(
                        string.Empty,
                        page,
                        ReminderPageSize,
                        new PatronAdvancedSearchRequest { ExpiryDateFrom = date, ExpiryDateTo = date }),
                    cancellationToken);
                if (!result.IsSuccess)
                {
                    return false;
                }

                foreach (var patron in result.Value.Patrons)
                {
                    var cardNumber = CardNumber(patron.CardNumber);
                    foreach (var chat in ChatsOf(byPatron, patron.Id))
                    {
                        var text = $"Your membership {Escape(cardNumber)} expires on {date}.";
                        await RemindAsync(chat.ChatId, cardNumber, "expiry", text, cancellationToken);
                    }
                }

                if (result.Value.Patrons.Count == 0 || page * ReminderPageSize >= result.Value.Total)
                {
                    break;
                }
            }
        }

        return true;
    }

    private async Task RemindAsync(long chatId, string? cardNumber, string reminder, string text, CancellationToken cancellationToken)
    {
        var sent = await SendAsync(chatId, text, null, cancellationToken) is not null;
        logger.LogInformation(
            "Telegram reminder {Command} to chat {ChatId}, card {CardNumber}: {Outcome}",
            reminder,
            chatId,
            cardNumber,
            sent ? "sent" : "not_sent");
    }

    private static Dictionary<int, List<TelegramChatStore.Chat>> ByPatron(IReadOnlyList<TelegramChatStore.Chat> registered) =>
        registered.GroupBy(chat => chat.PatronId).ToDictionary(group => group.Key, group => group.ToList());

    private static IReadOnlyList<TelegramChatStore.Chat> ChatsOf(Dictionary<int, List<TelegramChatStore.Chat>> byPatron, string? patronId) =>
        int.TryParse(patronId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && byPatron.TryGetValue(id, out var found)
            ? found
            : [];

    /// <summary>Sends <paramref name="html"/> and returns the outcome to log, or "not_sent" when Telegram refused it.</summary>
    private async Task<string> ReplyAsync(long chatId, string html, string outcome, CancellationToken cancellationToken) =>
        await SendAsync(chatId, html, null, cancellationToken) is null ? "not_sent" : outcome;

    /// <summary>Sends a message in HTML. When Telegram refuses it, logs the failure and returns <c>null</c> (part 5).</summary>
    private async Task<Message?> SendAsync(long chatId, string html, InlineKeyboardMarkup? buttons, CancellationToken cancellationToken)
    {
        try
        {
            return await bot.SendMessage(chatId, html, ParseMode.Html, replyMarkup: buttons, cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Telegram did not accept a message for chat {ChatId}.", chatId);
            return null;
        }
    }

    /// <summary>The name of the command that a message holds, for the log; never the message itself.</summary>
    private static string CommandOf(string text)
    {
        if (text.StartsWith("reg#", StringComparison.Ordinal) || text.StartsWith("Reg#", StringComparison.Ordinal))
        {
            return "reg#";
        }

        foreach (var command in (string[])["/search", "/publisher"])
        {
            if (text == command || (text.StartsWith(command, StringComparison.Ordinal) && char.IsWhiteSpace(text[command.Length])))
            {
                return command;
            }
        }

        return text is "/start" or "/help" or "/register" or "/due" or "/renew" or "/reservation" or "/settings"
            or "/reminder_on" or "/reminder_off"
            ? text
            : "other";
    }

    /// <summary>
    /// The patron text for a refusal code (part 3). The texts of errors.en.json address staff, so the bot holds its own.
    /// </summary>
    internal static string PatronText(string code) => code switch
    {
        "renewals.limit_reached" => "No renewals left.",
        "renewals.reserved" => "Another patron has reserved this book.",
        "renewals.overdue" => "The book is overdue. Please return it to the library.",
        "renewals.too_soon" => "It is too early to renew this book.",
        "renewals.patron_expired" or "reservations.patron_expired" => "Your membership has expired.",
        "renewals.patron_owes" or "reservations.patron_owes" => "You owe the library money. Please pay at the library.",
        "reservations.already_reserved" => "You have already reserved this book.",
        "reservations.limit_reached" => "You have reached your reservation limit.",
        "reservations.no_copies" => "This book has no copies.",
        _ => ContactLibrary,
    };

    private static string Code(ApplicationError error) => error.Definition.Code;

    /// <summary>
    /// Escapes text from Koha for Telegram's HTML formatting (rule 6). Telegram reads only <c>&lt;</c>, <c>&gt;</c>, and
    /// <c>&amp;</c> in text; <c>*</c> and <c>_</c> have no meaning in HTML.
    /// </summary>
    internal static string Escape(string? text) =>
        (text ?? string.Empty).Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>A card number as Minioasis shows it: zero-padded to 4 digits when it is a number, such as 0415.</summary>
    internal static string CardNumber(string? cardNumber) =>
        NumberOf(cardNumber) is { } number ? number.PadLeft(4, '0') : cardNumber ?? string.Empty;

    /// <summary>The ASCII digits of a card number without leading zeros, or <c>null</c> when it is not a positive number.</summary>
    private static string? NumberOf(string? text)
    {
        var trimmed = text?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.All(char.IsAsciiDigit) && trimmed.TrimStart('0') is { Length: > 0 } number
            ? number
            : null;
    }

    private static string Digits(string text) => string.Concat(text.Where(char.IsAsciiDigit));

    private static string Id(int patronId) => patronId.ToString(CultureInfo.InvariantCulture);

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A chat's last search: the message that shows it, its kind, and its words.</summary>
    private sealed record LastSearch(int MessageId, bool ByPublisher, string Words);
}
