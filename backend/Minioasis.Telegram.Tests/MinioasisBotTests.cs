using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Minioasis.Application;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;
using Minioasis.Telegram.Tests.TestDoubles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Xunit;

namespace Minioasis.Telegram.Tests;

public sealed class MinioasisBotTests : IDisposable
{
    private static readonly TimeZoneInfo LibraryTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur");

    /// <summary>The tests' clock: 2026-12-17 at 10:00 in the library's time zone.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));

    private static readonly DateOnly Today = new(2026, 12, 17);

    private readonly string folder = Directory.CreateTempSubdirectory("minioasis-telegram-").FullName;
    private readonly FakeKoha koha = new();
    private readonly RecordingTelegram telegram = new();
    private readonly TelegramChatStore chats;
    private readonly MinioasisBot bot;

    public MinioasisBotTests()
    {
        chats = new TelegramChatStore(Path.Combine(folder, "telegram.db"));
        var clock = new FixedClock(Now);
        var calendar = new LibraryCalendar(clock, LibraryTimeZone);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton(calendar);
        services.AddSingleton(LostBookCharge.TryCreate("2", out var lostCharge) ? lostCharge : throw new InvalidOperationException());
        services.AddApplication();
        services.AddSingleton<IListPatronCategoriesGateway>(koha);
        services.AddSingleton<ISearchPatronsGateway>(koha);
        services.AddSingleton<IGetPatronGateway>(koha);
        services.AddSingleton<IGetRenewalsAllowedGateway>(koha);
        services.AddSingleton<IListPatronLoansGateway>(koha);
        services.AddSingleton<IListPatronTypeLimitsGateway>(koha);
        services.AddSingleton<IPatronAccountGateway>(koha);
        services.AddSingleton<IListReadyReservationsGateway>(koha);
        services.AddSingleton<IListPatronReservationsGateway>(koha);
        services.AddSingleton<IMembershipGateway>(koha);
        services.AddSingleton<IFindItemByBarcodeGateway>(koha);
        services.AddSingleton<IRenewLoanGateway>(koha);
        services.AddSingleton<ITitleShelfGateway>(koha);
        services.AddSingleton<IPlaceReservationGateway>(koha);
        services.AddSingleton<IListMaterialTypesGateway>(koha);
        services.AddSingleton<ISearchCatalogueListGateway>(koha);
        services.AddSingleton<ISearchTitlesGateway>(koha);
        var provider = services.BuildServiceProvider();
        bot = new MinioasisBot(
            new TelegramBotClient(new TelegramBotClientOptions("123:test"), new HttpClient(telegram)),
            chats,
            provider.GetRequiredService<IServiceScopeFactory>(),
            calendar,
            clock,
            3,
            NullLogger<MinioasisBot>.Instance);
        chats.CreateAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Theory]
    [InlineData("reg#0415#0124444333")]
    [InlineData("reg#415#0124444333")]
    [InlineData("Reg#0415#012-444 4333")]
    public async Task A_card_number_and_mobile_that_match_register_the_chat(string message)
    {
        koha.Patrons.Add(FakeKoha.Patron(77, "415", "012-444 4333"));

        await SendAsync(10, message);

        Assert.Equal([MinioasisBot.RegistrationSuccessful], telegram.TextsTo(10));
        Assert.Equal(new TelegramChatStore.Chat(10, 77, true), await chats.FindAsync(10, CancellationToken.None));
    }

    [Theory]
    [InlineData("reg#0415#0129999999", "0124444333")]
    [InlineData("reg#0415#0124444333", "+60124444333")]
    [InlineData("reg#0415#0124444333", "0124444333 / 0135556666")]
    [InlineData("reg#0415#", null)]
    [InlineData("reg#0416#0124444333", "0124444333")]
    [InlineData("reg#0415", "0124444333")]
    public async Task A_card_number_and_mobile_that_do_not_match_register_nothing(string message, string? kohaMobile)
    {
        koha.Patrons.Add(FakeKoha.Patron(77, "415", kohaMobile));

        await SendAsync(10, message);

        Assert.Equal([MinioasisBot.RegistrationFailed], telegram.TextsTo(10));
        Assert.Null(await chats.FindAsync(10, CancellationToken.None));
    }

    [Fact]
    public async Task A_registered_chat_cannot_register_again_and_keeps_its_link()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Patrons.Add(FakeKoha.Patron(88, "500", "0124444333"));

        await SendAsync(10, "reg#0500#0124444333");
        await SendAsync(10, "/register");

        Assert.Equal([MinioasisBot.AlreadyRegistered, MinioasisBot.AlreadyRegistered], telegram.TextsTo(10));
        Assert.Equal(77, (await chats.FindAsync(10, CancellationToken.None))!.PatronId);
    }

    [Fact]
    public async Task Registration_while_Koha_is_unavailable_says_so_and_registers_nothing()
    {
        koha.Unavailable = true;

        await SendAsync(10, "reg#0415#0124444333");

        Assert.Equal([MinioasisBot.Unavailable], telegram.TextsTo(10));
        Assert.Null(await chats.FindAsync(10, CancellationToken.None));
    }

    [Theory]
    [InlineData("/due")]
    [InlineData("/renew")]
    [InlineData("/reservation")]
    [InlineData("/settings")]
    [InlineData("/reminder_on")]
    [InlineData("/reminder_off")]
    public async Task A_patron_command_from_an_unregistered_chat_gets_member_not_found(string command)
    {
        await SendAsync(10, command);

        Assert.Equal([MinioasisBot.MemberNotFound], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reserve_this_book_from_an_unregistered_chat_gets_member_not_found()
    {
        await bot.HandleUpdateAsync(
            new Update
            {
                Id = 1,
                CallbackQuery = new CallbackQuery
                {
                    Id = "q1",
                    Data = "reserve:5",
                    Message = new Message { Id = 3, Chat = new Chat { Id = 10 } },
                },
            },
            CancellationToken.None);

        Assert.Equal([MinioasisBot.MemberNotFound], telegram.TextsTo(10));
    }

    [Fact]
    public async Task A_page_button_of_an_earlier_search_asks_to_search_again()
    {
        await bot.HandleUpdateAsync(
            new Update
            {
                Id = 1,
                CallbackQuery = new CallbackQuery
                {
                    Id = "q1",
                    Data = "page:2",
                    Message = new Message { Id = 3, Chat = new Chat { Id = 10 } },
                },
            },
            CancellationToken.None);

        Assert.Equal([MinioasisBot.SearchAgain], telegram.TextsTo(10));
    }

    [Fact]
    public async Task The_reminder_setting_switches_off_and_on()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);

        await SendAsync(10, "/reminder_off");
        Assert.False((await chats.FindAsync(10, CancellationToken.None))!.Reminder);
        await SendAsync(10, "/reminder_on");

        Assert.True((await chats.FindAsync(10, CancellationToken.None))!.Reminder);
        Assert.Equal([MinioasisBot.ReminderOff, MinioasisBot.ReminderOn], telegram.TextsTo(10));
    }

    [Fact]
    public void Text_from_Koha_is_escaped_for_HTML()
    {
        Assert.Equal("a_b *c* &lt;i&gt; &amp; d", MinioasisBot.Escape("a_b *c* <i> & d"));

        var text = MinioasisBot.TitleText(new TitleResponse
        {
            Id = "5",
            Title = "<b>Fish & Chips</b>",
            Author = "O'Brien_<x>",
            Copies =
            [
                new CopyResponse("1", null, null, null, null, ["checked_out", "odd<code>"], new ReturnPersonResponse("7", "123", "Ali bin Ahmad"), 0, null, null, null),
            ],
        });

        // The bot acts only for the patron linked to the chat, so it never shows another patron as a copy's borrower.
        Assert.Equal(
            "<b>&lt;b&gt;Fish &amp; Chips&lt;/b&gt;</b>\nAuthor: O'Brien_&lt;x&gt;\nPublisher: \nCopies:\n1. Checked out, odd&lt;code&gt;",
            text);
    }

    [Theory]
    [InlineData("renewals.limit_reached", "No renewals left.")]
    [InlineData("renewals.reserved", "Another patron has reserved this book.")]
    [InlineData("renewals.overdue", "The book is overdue. Please return it to the library.")]
    [InlineData("renewals.too_soon", "It is too early to renew this book.")]
    [InlineData("renewals.patron_expired", "Your membership has expired.")]
    [InlineData("reservations.patron_expired", "Your membership has expired.")]
    [InlineData("renewals.patron_owes", "You owe the library money. Please pay at the library.")]
    [InlineData("reservations.patron_owes", "You owe the library money. Please pay at the library.")]
    [InlineData("renewals.patron_blocked", "Please contact the library.")]
    [InlineData("reservations.patron_blocked", "Please contact the library.")]
    [InlineData("reservations.already_reserved", "You have already reserved this book.")]
    [InlineData("reservations.limit_reached", "You have reached your reservation limit.")]
    [InlineData("reservations.no_copies", "This book has no copies.")]
    [InlineData("renewals.refused", "Please contact the library.")]
    [InlineData("reservations.title_not_found", "Please contact the library.")]
    public void Each_refusal_code_has_its_patron_text(string code, string text) =>
        Assert.Equal(text, MinioasisBot.PatronText(code));

    [Fact]
    public async Task Each_reminder_goes_to_the_chats_of_its_patrons()
    {
        // Patron 1, linked from chat 11 with the reminder on and chat 12 with it off, has a loan due in 3 days.
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        await chats.AddAsync(12, 1, Now, CancellationToken.None);
        await chats.SetReminderAsync(12, false, CancellationToken.None);
        koha.Loans[1] = [FakeKoha.Loan(101, "Due <soon>", At(Today.AddDays(3)))];

        // Patron 2 has a loan due in 4 days, which is not yet reminded, and a membership that expires in 14 days.
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        koha.Loans[2] = [FakeKoha.Loan(201, "Due later", At(Today.AddDays(4)))];
        koha.Patrons.Add(FakeKoha.Patron(2, "15", null, "2026-12-31"));

        // Patron 3 has an overdue loan, a reservation ready for collection, and a membership that expires in 7 days.
        await chats.AddAsync(31, 3, Now, CancellationToken.None);
        koha.Loans[3] = [FakeKoha.Loan(301, "Overdue", At(Today.AddDays(-2)))];
        koha.Ready.Add(Ready(1, 3, "Ready & waiting"));
        koha.Patrons.Add(FakeKoha.Patron(3, "300", null, "2026-12-24"));

        // Patrons 8 and 9 are not registered; patron 4's membership expires in 13 days.
        koha.Ready.Add(Ready(2, 9, "Someone else's"));
        koha.Patrons.Add(FakeKoha.Patron(8, "800", null, "2026-12-31"));
        await chats.AddAsync(41, 4, Now, CancellationToken.None);
        koha.Patrons.Add(FakeKoha.Patron(4, "400", null, "2026-12-30"));

        await bot.SendRemindersAsync(Today, CancellationToken.None);

        Assert.Equal(
            ["1. <b>Due &lt;soon&gt;</b>\n    Due: 2026-12-20\n\n" + MinioasisBot.LoanReminderNote],
            telegram.TextsTo(11));
        Assert.Empty(telegram.TextsTo(12));
        Assert.Equal(["Your membership 0015 expires on 2026-12-31."], telegram.TextsTo(21));
        Assert.Equal(
            [
                "1. <b>Overdue</b>\n    Due: 2026-12-15 (overdue)\n\n" + MinioasisBot.LoanReminderNote,
                "Your reservation <b>Ready &amp; waiting</b> is ready for collection.",
                "Your membership 0300 expires on 2026-12-24.",
            ],
            telegram.TextsTo(31));
        Assert.Empty(telegram.TextsTo(41));
        Assert.Equal(new HashSet<long> { 11, 21, 31 }, telegram.Recipients);
    }

    [Fact]
    public async Task A_reminder_run_while_Koha_is_unavailable_sends_nothing()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        koha.Unavailable = true;

        await bot.SendRemindersAsync(Today, CancellationToken.None);

        Assert.Empty(telegram.Calls);
    }

    [Fact]
    public void The_reminders_run_at_21_00_in_the_library_time_zone()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 21, 0, 0, TimeSpan.FromHours(8)), bot.NextReminderAt(Now));
        Assert.Equal(
            new DateTimeOffset(2026, 12, 18, 21, 0, 0, TimeSpan.FromHours(8)),
            bot.NextReminderAt(new DateTimeOffset(2026, 12, 17, 21, 0, 0, TimeSpan.FromHours(8))));
    }

    [Fact]
    public async Task Registration_whose_link_cannot_be_saved_says_so_and_registers_nothing()
    {
        koha.Patrons.Add(FakeKoha.Patron(77, "415", "0124444333"));
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(folder, "telegram.db")};Pooling=False"))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER refuse BEFORE INSERT ON telegram_chat BEGIN SELECT RAISE(FAIL, 'disk full'); END";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await SendAsync(10, "reg#0415#0124444333");

        Assert.Equal([MinioasisBot.RegistrationNotSaved], telegram.TextsTo(10));
        Assert.Null(await chats.FindAsync(10, CancellationToken.None));
    }

    [Fact]
    public async Task Due_lists_the_loans_of_the_linked_patron_escaped_with_the_overdue_mark()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Patrons.Add(FakeKoha.Patron(77, "415", null, "2027-06-30"));
        koha.Loans[77] = [FakeKoha.Loan(1, "Fish <&> Chips", At(Today.AddDays(5))), FakeKoha.Loan(2, "Late", At(Today.AddDays(-2)))];
        koha.Loans[78] = [FakeKoha.Loan(3, "Not mine", At(Today.AddDays(1)))];

        await SendAsync(10, "/due");

        Assert.Equal(
            [
                "1. <b>Fish &lt;&amp;&gt; Chips</b>\n    Due: 2026-12-22, renewals: 0\n"
                + "2. <b>Late</b>\n    Due: 2026-12-15, renewals: 0 (overdue)\n"
                + "\nCard: 0415\nMembership expires: 2027-06-30\nToday: 2026-12-17",
            ],
            telegram.TextsTo(10));
    }

    [Fact]
    public async Task Renew_renews_each_loan_of_the_linked_patron_and_stops_when_Koha_is_unavailable()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        // The loans are renewed in the order of the list, the latest checkout first.
        koha.Loans[77] =
        [
            FakeKoha.Loan(4, "Not tried", At(Today.AddDays(2))),
            FakeKoha.Loan(3, "Koha down", At(Today.AddDays(3))),
            FakeKoha.Loan(2, "Renewed & due", At(Today.AddDays(4))),
            FakeKoha.Loan(1, "Refused <1>", At(Today.AddDays(5))),
        ];
        koha.Loans[78] = [FakeKoha.Loan(5, "Not mine", At(Today.AddDays(2)))];
        koha.Renewals[1] = RenewLoanGatewayResult.Failed(RenewLoanOutcome.LimitReached);
        koha.RenewalFailures.Add(3);

        await SendAsync(10, "/renew");

        Assert.Equal(
            [
                "<b>Refused &lt;1&gt;</b>: not renewed: No renewals left.\n"
                + "<b>Renewed &amp; due</b>: renewed, due 2027-01-04\n"
                + MinioasisBot.Unavailable + "\n"
                + MinioasisBot.CheckLoans,
            ],
            telegram.TextsTo(10));
        Assert.Equal([1, 2, 3], koha.RenewalsAsked);
    }

    [Fact]
    public async Task Renew_stops_when_the_caller_cancels_and_sends_nothing()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Loans[77] = [FakeKoha.Loan(2, "Second", At(Today.AddDays(4))), FakeKoha.Loan(1, "First", At(Today.AddDays(5)))];
        using var cancellation = new CancellationTokenSource();
        koha.CancelOnRenewal = cancellation;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => bot.HandleUpdateAsync(
            new Update { Id = 1, Message = new Message { Id = 1, Chat = new Chat { Id = 10 }, Text = "/renew" } },
            cancellation.Token));

        Assert.Equal([1], koha.RenewalsAsked);
        Assert.Empty(telegram.TextsTo(10));
    }

    [Theory]
    [InlineData("/due")]
    [InlineData("/renew")]
    [InlineData("/reservation")]
    [InlineData("/search fish")]
    public async Task A_command_while_Koha_is_unavailable_says_so(string command)
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Unavailable = true;

        await SendAsync(10, command);

        Assert.Equal([MinioasisBot.Unavailable], telegram.TextsTo(10));
    }

    [Fact]
    public async Task The_reminder_setting_switches_while_Koha_is_unavailable()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Unavailable = true;

        await SendAsync(10, "/reminder_off");

        Assert.False((await chats.FindAsync(10, CancellationToken.None))!.Reminder);
        Assert.Equal([MinioasisBot.ReminderOff], telegram.TextsTo(10));
    }

    [Fact]
    public async Task An_unexpected_failure_answers_that_the_library_system_is_not_available()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Throws = new InvalidOperationException("An unknown outcome.");

        await SendAsync(10, "/due");

        Assert.Equal([MinioasisBot.Unavailable], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reservation_lists_each_reservation_with_its_state()
    {
        // Step 6: the place in the queue without a date, the last day of a book ready for collection, and any other
        // state as being set aside.
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Reservations[77] =
        [
            Stored(3, 77, "Emma", new DateOnly(2026, 12, 12), "T", 0, null),
            Stored(1, 77, "The Hobbit", new DateOnly(2026, 12, 10), null, 3, null),
            Stored(2, 77, "Dune", new DateOnly(2026, 12, 11), "W", 0, new DateOnly(2027, 1, 2)),
        ];

        await SendAsync(10, "/reservation");

        Assert.Equal(
            [
                "1. <b>The Hobbit</b>\n    Reserved: 2026-12-10\n    Number 3 in the queue\n"
                + "2. <b>Dune</b>\n    Reserved: 2026-12-11\n    Ready for collection until 2027-01-02\n"
                + "3. <b>Emma</b>\n    Reserved: 2026-12-12\n    Being set aside for you",
            ],
            telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reservation_ready_for_collection_without_a_last_day_shows_no_date()
    {
        // Koha's waiting reservation may hold no expiration date; the bot then shows the state without one.
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Reservations[77] = [Stored(2, 77, "Dune", new DateOnly(2026, 12, 11), "W", 0, null)];

        await SendAsync(10, "/reservation");

        Assert.Equal(["1. <b>Dune</b>\n    Reserved: 2026-12-11\n    Ready for collection"], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reservation_without_any_reservation_says_so()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);

        await SendAsync(10, "/reservation");

        Assert.Equal([MinioasisBot.NoReservation], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reserve_this_book_reserves_for_the_linked_patron_and_gives_the_place_in_the_queue()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Placement = PlaceReservationGatewayResult.Placed(Stored(1, 77, "Title", Today, null, 4, null));

        await PressAsync(10, 3, "reserve:5");

        Assert.Equal(["Reserved. You are number 4 in the queue. /reservation"], telegram.TextsTo(10));
        Assert.Equal([(77, 5)], koha.PlacementsAsked);
    }

    [Fact]
    public async Task Reserve_this_book_reserves_a_title_whose_copy_is_on_the_shelf()
    {
        // Brief 023, decision 3, through the same use case as the staff screens (brief 038, rule 4). The new
        // reservation waits in the queue as number 1 (step 9).
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.CopyOnShelf = true;

        await PressAsync(10, 3, "reserve:5");

        Assert.Equal(["Reserved. You are number 1 in the queue. /reservation"], telegram.TextsTo(10));
        Assert.Equal([(77, 5)], koha.PlacementsAsked);
    }

    [Fact]
    public async Task Reserve_this_book_that_does_not_wait_in_the_queue_gives_no_place()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Placement = PlaceReservationGatewayResult.Placed(Stored(1, 77, "Title", Today, "W", 0, Today.AddDays(7)));

        await PressAsync(10, 3, "reserve:5");

        Assert.Equal([MinioasisBot.Reserved], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reserve_this_book_answers_a_refusal()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Placement = PlaceReservationGatewayResult.Failed(PlaceReservationOutcome.LimitReached);

        await PressAsync(10, 3, "reserve:5");

        Assert.Equal(["Reservation failed: You have reached your reservation limit."], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Reserve_this_book_while_Koha_is_unavailable_says_so()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.PlacementFails = true;

        await PressAsync(10, 3, "reserve:5");

        Assert.Equal([MinioasisBot.Unavailable], telegram.TextsTo(10));
        Assert.Equal([(77, 5)], koha.PlacementsAsked);
    }

    [Fact]
    public async Task Search_lists_the_titles_escaped_and_only_the_last_search_turns_its_page()
    {
        koha.Titles.Add(Title(1, "<i>Fish</i> & Chips", "A_<b>"));
        for (var id = 2; id <= 6; id++)
        {
            koha.Titles.Add(Title(id, $"Book {id}", null));
        }

        await SendAsync(10, "/search fish");
        await PressAsync(10, 99, "page:2");
        await PressAsync(10, 1, "page:2");

        Assert.Equal(
            [
                "1. <b>&lt;i&gt;Fish&lt;/i&gt; &amp; Chips</b>, A_&lt;b&gt;\n2. <b>Book 2</b>\n3. <b>Book 3</b>\n4. <b>Book 4</b>\n5. <b>Book 5</b>",
                MinioasisBot.SearchAgain,
            ],
            telegram.TextsTo(10));
        var edit = Assert.Single(telegram.Calls, call => call.Method == "editMessageText");
        Assert.Equal(1, edit.Body.GetProperty("message_id").GetInt32());
        Assert.Equal("6. <b>Book 6</b>", edit.Body.GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_reminder_that_Telegram_refuses_does_not_stop_the_others()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        koha.Loans[1] = [FakeKoha.Loan(101, "Blocked", At(Today.AddDays(1)))];
        koha.Loans[2] = [FakeKoha.Loan(201, "Delivered", At(Today.AddDays(1)))];
        telegram.Refused.Add(11);

        await bot.SendRemindersAsync(Today, CancellationToken.None);

        Assert.Equal(["1. <b>Delivered</b>\n    Due: 2026-12-18\n\n" + MinioasisBot.LoanReminderNote], telegram.TextsTo(21));
    }

    private Task SendAsync(long chatId, string text) =>
        bot.HandleUpdateAsync(
            new Update { Id = 1, Message = new Message { Id = 1, Chat = new Chat { Id = chatId }, Text = text } },
            CancellationToken.None);

    private Task PressAsync(long chatId, int messageId, string data) =>
        bot.HandleUpdateAsync(
            new Update
            {
                Id = 1,
                CallbackQuery = new CallbackQuery
                {
                    Id = "q1",
                    Data = data,
                    Message = new Message { Id = messageId, Chat = new Chat { Id = chatId } },
                },
            },
            CancellationToken.None);

    private static FoundTitle Title(int id, string title, string? author)
    {
        TitleId.TryCreate(id, out var titleId);
        return new FoundTitle(titleId!, title, author, null, null, [], null);
    }

    /// <summary>The end of <paramref name="date"/> in the library's time zone, as Koha gives a due time.</summary>
    private static DateTimeOffset At(DateOnly date) => new(date.ToDateTime(new TimeOnly(23, 59)), TimeSpan.FromHours(8));

    private static ReadyReservation Ready(int id, int patronId, string title)
    {
        ReservationId.TryCreate(id, out var reservationId);
        PatronId.TryCreate(patronId, out var patron);
        return new ReadyReservation(reservationId!, 5, title, null, new ReadyPatron(patron!, "300", "First", "Last", null), Today, Today.AddDays(7));
    }

    private static StoredReservation Stored(int id, int patronId, string title, DateOnly reservedOn, string? status, int priority, DateOnly? lastDay)
    {
        ReservationId.TryCreate(id, out var reservationId);
        PatronId.TryCreate(patronId, out var patron);
        return new StoredReservation(reservationId!, patron!, 5, title, reservedOn, status, priority, null, null, lastDay, Suspended: false);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
