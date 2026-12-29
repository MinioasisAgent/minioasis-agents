using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Models;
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
using Minioasis.Application.Titles.Models;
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
/// The patrons' Telegram bot (brief 038): the commands, their texts, the daily reminders, the notices of staff actions,
/// and the formatting. It fetches messages by long polling and answers each one in turn. It calls only the use cases of
/// Minioasis.Application, each resolved in a scope of its own update, reminder run, or notice, so every library rule
/// stays there. The rules about Telegram itself are here: the registration check (rule 1), the patron a chat acts for
/// (rule 3), who receives each reminder (step 11), and which chats receive each notice (steps 13 and 14).
/// </summary>
internal sealed class MinioasisBot(
    ITelegramBotClient bot,
    TelegramChatStore chats,
    TelegramNoticeQueue notices,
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
    internal const int ReminderHour = 21;

    /// <summary>
    /// The hour at which the books that Koha set aside overnight are announced, at the library's local time (step 14;
    /// decision 11).
    /// </summary>
    internal const int MorningHour = 7;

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
        await Task.WhenAll(
            PollAsync(stoppingToken),
            RunDailyAsync(ReminderHour, SendRemindersAsync, stoppingToken),
            RunDailyAsync(MorningHour, SendMorningNoticesAsync, stoppingToken),
            SendQueuedNoticesAsync(stoppingToken));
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
            result = await services.GetRequiredService<SearchTitlesUseCase>()
                .ExecuteAsync(request, countOnShelf: false, cancellationToken);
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
                .ExecuteAsync(new PlaceReservationRequest(Id(patronId), titleId, PlacedByPatron: true), cancellationToken);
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

    /// <summary>
    /// Waits for <paramref name="hour"/> o'clock at the library's local time each day, and then runs
    /// <paramref name="run"/> for that day: the reminders at 21:00 (step 11) and the morning notices at 07:00 (step 14).
    /// </summary>
    private async Task RunDailyAsync(int hour, Func<DateOnly, CancellationToken, Task> run, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            try
            {
                await Task.Delay(NextRunAt(now, hour) - now, timeProvider, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await run(calendar.Today(), cancellationToken);
        }
    }

    /// <summary>The next <paramref name="hour"/> o'clock at the library's local time after <paramref name="now"/>.</summary>
    internal DateTimeOffset NextRunAt(DateTimeOffset now, int hour)
    {
        var today = calendar.DateOf(now);
        var todayAt = calendar.StartOf(today).AddHours(hour);
        return todayAt > now ? todayAt : calendar.StartOf(today.AddDays(1)).AddHours(hour);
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
                    var text = ReadyText(reservation.Title, reservation.LastDay);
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

    /// <summary>
    /// Sends the notices that staff actions hand over (step 13), one action at a time and in order, until the backend
    /// stops.
    /// </summary>
    internal async Task SendQueuedNoticesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var action in notices.Reader.ReadAllAsync(cancellationToken))
            {
                await SendNoticesAsync(action, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The backend stops; a notice that still waits is lost (decision 12).
        }
    }

    /// <summary>
    /// Announces the books that Koha set aside overnight (step 14): the ready notice for each reservation that became
    /// ready on <paramref name="today"/>, and the queue notice to every patron still waiting for the same title. When
    /// Koha cannot be reached, the run is logged and not repeated; the reminder of step 11 still tells the patron that
    /// evening (part 5, "Notices"). Any other failure is also logged, so that the next day's run still takes place.
    /// </summary>
    internal async Task SendMorningNoticesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        List<PatronNotice> ready = [];
        List<PatronNotice> queues = [];
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var useCase = scope.ServiceProvider.GetRequiredService<ListReadyReservationsUseCase>();
            for (var page = 1; ; page++)
            {
                var result = await useCase.ExecuteAsync(
                    new ListReadyReservationsRequest(page.ToString(CultureInfo.InvariantCulture), ReminderPageSize.ToString(CultureInfo.InvariantCulture)),
                    cancellationToken);
                if (!result.IsSuccess)
                {
                    logger.LogError("The Telegram morning notices of {Date} stopped, because a list could not be read.", Date(today));
                    return;
                }

                foreach (var reservation in result.Value.Reservations.Where(reservation => reservation.ReadySince == today))
                {
                    if (!PatronId.TryCreate(reservation.Patron?.Id, out var patronId) || !TitleId.TryCreate(reservation.TitleId, out var titleId))
                    {
                        continue;
                    }

                    ready.Add(new PatronNotice.ReadyForCollection(
                        patronId, reservation.Patron!.CardNumber, titleId, reservation.Title, reservation.LastDay));
                    if (!queues.OfType<PatronNotice.QueueMoved>().Any(queue => queue.TitleId == titleId))
                    {
                        queues.Add(new PatronNotice.QueueMoved(titleId, reservation.Title, FromPlace: 1, ToPlace: null));
                    }
                }

                if (result.Value.Reservations.Count == 0 || page * ReminderPageSize >= result.Value.Total)
                {
                    break;
                }
            }
        }
        catch (KohaFailedException exception)
        {
            logger.LogError(exception, "The Telegram morning notices of {Date} stopped, because the library system is not available.", Date(today));
            return;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "The Telegram morning notices of {Date} failed.", Date(today));
            return;
        }

        await SendNoticesAsync([.. ready, .. queues], cancellationToken);
    }

    /// <summary>
    /// Sends the notices of one staff action, or of the morning run, to every chat registered for each patron concerned,
    /// whatever its reminder setting (steps 13 and 14). A notice that needs a title's reservations reads them after the
    /// action, once for each title; when that read fails, the notices that need it are not sent, and the failure is
    /// logged (part 5, "Notices"). Any other failure is logged and ends the action's notices.
    /// </summary>
    internal async Task SendNoticesAsync(IReadOnlyList<PatronNotice> action, CancellationToken cancellationToken)
    {
        try
        {
            var byPatron = ByPatron(await chats.ListAsync(cancellationToken));
            if (byPatron.Count == 0)
            {
                return;
            }

            await using var scope = scopes.CreateAsyncScope();
            var titles = new Dictionary<int, TitleReservationsResponse?>();
            foreach (var notice in action)
            {
                foreach (var text in await NoticeTextsAsync(scope.ServiceProvider, notice, byPatron, titles, cancellationToken))
                {
                    foreach (var chat in byPatron.GetValueOrDefault(text.PatronId) ?? [])
                    {
                        var sent = await SendAsync(chat.ChatId, text.Html, null, cancellationToken) is not null;
                        logger.LogInformation(
                            "Telegram notice {Notice} to chat {ChatId}, card {CardNumber}: {Outcome}",
                            text.Kind,
                            chat.ChatId,
                            text.CardNumber is null ? null : CardNumber(text.CardNumber),
                            sent ? "sent" : "not_sent");
                    }
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "The Telegram notices of a staff action failed.");
        }
    }

    /// <summary>
    /// The texts of one notice (step 13), each for one patron. A value that is unknown is left out, as /reservation
    /// leaves it out. A notice whose title's reservations cannot be read has no text.
    /// </summary>
    private async Task<IReadOnlyList<NoticeText>> NoticeTextsAsync(
        IServiceProvider services,
        PatronNotice notice,
        Dictionary<int, List<TelegramChatStore.Chat>> byPatron,
        Dictionary<int, TitleReservationsResponse?> titles,
        CancellationToken cancellationToken)
    {
        switch (notice)
        {
            case PatronNotice.CheckedOut checkedOut:
                return [new(checkedOut.PatronId.Value, checkedOut.CardNumber, "checked_out", $"Checked out{Colon(checkedOut.Title)}. Due {Date(checkedOut.DueDate)}.")];
            case PatronNotice.CheckedIn checkedIn:
                return [new(checkedIn.PatronId.Value, checkedIn.CardNumber, "checked_in", $"Checked in{Colon(checkedIn.Title)}.")];
            case PatronNotice.ReadyForCollection ready:
                if (!byPatron.ContainsKey(ready.PatronId.Value))
                {
                    return [];
                }

                var (title, lastDay) = (ready.Title, ready.LastDay);
                if (title is null || lastDay is null)
                {
                    if (await ReadTitleAsync(services, ready.TitleId, titles, cancellationToken) is not { } read)
                    {
                        return [];
                    }

                    title ??= read.Title;
                    lastDay ??= read.Reservations
                        .FirstOrDefault(reservation => reservation.PatronId == ready.PatronId.ToString() && reservation.State == ReservationStates.ReadyForPickup)
                        ?.LastDay;
                }

                return [new(ready.PatronId.Value, ready.CardNumber, "ready", ReadyText(title, lastDay))];
            case PatronNotice.ReservationCancelled cancelled:
                return [new(cancelled.PatronId.Value, null, "cancelled", $"Your reservation{Named(cancelled.Title)} was cancelled.")];
            case PatronNotice.ReservationPlaced placed:
                return
                [
                    new(placed.PatronId.Value, placed.CardNumber, "reserved", placed.QueuePosition is { } position
                        ? string.Create(CultureInfo.InvariantCulture, $"Reserved{Colon(placed.Title)}. You are number {position} in the queue.")
                        : $"Reserved{Colon(placed.Title)}."),
                ];
            case PatronNotice.NoLongerReady noLongerReady:
                {
                    if (await ReadTitleAsync(services, noLongerReady.TitleId, titles, cancellationToken) is not { } read
                        || read.Reservations.FirstOrDefault(reservation => reservation.Id == noLongerReady.ReservationId.ToString()) is not { } reservation
                        || !PatronId.TryCreate(reservation.PatronId, out var patronId))
                    {
                        return [];
                    }

                    var text = $"Your reservation{Named(noLongerReady.Title ?? read.Title)} is no longer ready for collection. You are number 1 in the queue.";
                    return [new(patronId.Value, null, "no_longer_ready", text)];
                }

            case PatronNotice.QueueMoved queue:
                {
                    if (await ReadTitleAsync(services, queue.TitleId, titles, cancellationToken) is not { } read)
                    {
                        return [];
                    }

                    var named = Named(queue.Title ?? read.Title);
                    return
                    [
                        .. queue.Moved(read.Reservations)
                        .Where(reservation => PatronId.TryCreate(reservation.PatronId, out _))
                        .Select(reservation => new NoticeText(
                            int.Parse(reservation.PatronId, CultureInfo.InvariantCulture),
                            null,
                            "queue",
                            string.Create(CultureInfo.InvariantCulture, $"Your reservation{named}: you are now number {reservation.QueuePosition} in the queue."))),
                ];
                }

            case PatronNotice.FinesPaid paid:
                return [new(paid.PatronId.Value, paid.CardNumber, "payment", $"Payment received: {Amount(paid.Amount)}. Thank you.")];
            case PatronNotice.ChargeWaived waived:
                return [new(waived.PatronId.Value, waived.CardNumber, "waiver", $"Waived: {ChargeName(waived.ChargeKind)}, {Amount(waived.Amount)}.")];
            case PatronNotice.MembershipRenewed renewed:
                return
                [
                    new(renewed.PatronId.Value, null, "membership_renewed", renewed.RejoiningDeposit is { } deposit
                        ? $"Welcome back. Paid: fee {Amount(renewed.Fee)} and deposit {Amount(deposit)}. Your membership expires on {Date(renewed.ExpiryDate)}."
                        : $"Membership renewed. Fee paid: {Amount(renewed.Fee)}. Your membership now expires on {Date(renewed.ExpiryDate)}."),
                ];
            case PatronNotice.MembershipUpgraded upgraded:
                return
                [
                    new(
                        upgraded.PatronId.Value,
                        null,
                        "membership_upgraded",
                        $"Membership changed to {Escape(upgraded.PatronType)}. Fee paid: {Amount(upgraded.Fee)}. Your membership expires on {Date(upgraded.ExpiryDate)}."),
                ];
            case PatronNotice.MembershipEnded ended:
                return [new(ended.PatronId.Value, ended.CardNumber, "membership_ended", EndedText(ended))];
            default:
                throw new InvalidOperationException($"The bot has no text for the notice {notice.GetType().Name}.");
        }
    }

    /// <summary>
    /// The title's name and reservations after the action, read once for each title of an action (part 3, "Koha
    /// operations"), or <c>null</c> when they cannot be read, which is logged.
    /// </summary>
    private async Task<TitleReservationsResponse?> ReadTitleAsync(
        IServiceProvider services,
        TitleId titleId,
        Dictionary<int, TitleReservationsResponse?> titles,
        CancellationToken cancellationToken)
    {
        if (titles.TryGetValue(titleId.Value, out var known))
        {
            return known;
        }

        TitleReservationsResponse? read = null;
        try
        {
            var result = await services.GetRequiredService<ListTitleReservationsUseCase>()
                .ExecuteAsync(new ListTitleReservationsRequest(titleId.ToString()), cancellationToken);
            if (result.IsSuccess)
            {
                read = result.Value;
            }
            else
            {
                logger.LogError("The Telegram notices of title {TitleId} were not sent: {Outcome}", titleId.Value, Code(result.Error));
            }
        }
        catch (KohaFailedException exception)
        {
            logger.LogError(exception, "The Telegram notices of title {TitleId} were not sent, because the library system is not available.", titleId.Value);
        }

        titles[titleId.Value] = read;
        return read;
    }

    /// <summary>
    /// The notice of the end of a membership (step 13). The part about fines is left out when the patron owed nothing,
    /// and an amount of 0 handed back is left out.
    /// </summary>
    internal static string EndedText(PatronNotice.MembershipEnded ended)
    {
        var (deposit, owed) = (ended.Deposit, ended.Owed);
        var text = new StringBuilder("Your membership has ended.");
        switch (ended.Reason)
        {
            case TerminationReason.DepositDonated:
                var donated = ended.Donated ?? 0m;
                var rest = deposit - owed - donated;
                if (owed > 0m)
                {
                    text.Append(CultureInfo.InvariantCulture, $" Your deposit of {Amount(deposit)} paid fines of {Amount(owed)}.");
                }

                text.Append(CultureInfo.InvariantCulture, $" You donated {Amount(donated)} to the library")
                    .Append(rest > 0m ? $", and {Amount(rest)} was handed back to you." : ".")
                    .Append(" Thank you.");
                break;
            case TerminationReason.RulesBroken:
                text.Append(CultureInfo.InvariantCulture, $" The library keeps your deposit of {Amount(deposit)}")
                    .Append(owed > 0m ? $", and fines of {Amount(owed)} are still owed." : ".");
                break;
            default:
                if (owed > deposit)
                {
                    text.Append(CultureInfo.InvariantCulture, $" Your deposit of {Amount(deposit)} paid part of your fines of {Amount(owed)}, and you paid the remaining {Amount(owed - deposit)}.");
                }
                else if (owed > 0m)
                {
                    text.Append(CultureInfo.InvariantCulture, $" Your deposit of {Amount(deposit)} paid fines of {Amount(owed)}")
                        .Append(deposit > owed ? $", and {Amount(deposit - owed)} was handed back to you." : ".");
                }
                else if (deposit > 0m)
                {
                    text.Append(CultureInfo.InvariantCulture, $" Your deposit of {Amount(deposit)} was handed back to you.");
                }

                break;
        }

        return text.ToString();
    }

    /// <summary>The ready notice and reminder (steps 11 and 13), without the last day when it is unknown.</summary>
    internal static string ReadyText(string? title, DateOnly? lastDay) =>
        lastDay is { } day
            ? $"Your reservation{Named(title)} is ready for collection until {Date(day)}."
            : $"Your reservation{Named(title)} is ready for collection.";

    /// <summary>A charge as the Fines tab names it (brief 022, step 8).</summary>
    private static string ChargeName(string kind) => kind switch
    {
        "overdue" => "Overdue fine",
        "lost" => "Lost book",
        "enrolment" => "Enrolment fee",
        "membership_renewal" => "Membership renewal fee",
        "membership_upgrade" => "Membership upgrade fee",
        "processing" => "Processing fee",
        "rental" => "Rental fee",
        _ => "Other charge",
    };

    /// <summary>": " and the title in bold, or nothing when the title is unknown.</summary>
    private static string Colon(string? title) => string.IsNullOrEmpty(title) ? string.Empty : $": <b>{Escape(title)}</b>";

    /// <summary>A space and the title in bold, or nothing when the title is unknown.</summary>
    private static string Named(string? title) => string.IsNullOrEmpty(title) ? string.Empty : $" <b>{Escape(title)}</b>";

    /// <summary>An amount as staff see it: two decimal places and no currency sign.</summary>
    private static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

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

    /// <summary>One notice's text for one patron, with what the log names: the card number when the notice holds it, and the kind.</summary>
    private sealed record NoticeText(int PatronId, string? CardNumber, string Kind, string Html);
}
