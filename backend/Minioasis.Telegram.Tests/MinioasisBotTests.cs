using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Minioasis.Application;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Results;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;
using Minioasis.Telegram.Tests.TestDoubles;
using System.Diagnostics;
using Telegram.Bot;
using Telegram.Bot.Types;
using Xunit;

namespace Minioasis.Telegram.Tests;

[Collection(TelegramDatabaseCollection.Name)]
public sealed class MinioasisBotTests : IAsyncLifetime
{
    private static readonly TimeZoneInfo LibraryTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur");

    /// <summary>The tests' clock: 2026-12-17 at 10:00 in the library's time zone.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(8));

    private static readonly DateOnly Today = new(2026, 12, 17);

    private readonly FakeKoha koha = new();
    private readonly RecordingTelegram telegram = new();
    private readonly TelegramNoticeQueue notices = new();
    private readonly TelegramChatStore chats = TestTelegramDatabase.Store();
    private readonly MinioasisBot bot;
    private readonly ServiceProvider provider;

    public MinioasisBotTests()
    {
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
        services.AddSingleton<IListReservedCopiesGateway>(koha);
        services.Replace(ServiceDescriptor.Singleton<IPatronNoticeGateway>(notices));
        provider = services.BuildServiceProvider();
        bot = NewBot(clock);
    }

    public async ValueTask InitializeAsync() => await TestTelegramDatabase.ResetAsync();

    public ValueTask DisposeAsync() => provider.DisposeAsync();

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
                "Your reservation <b>Ready &amp; waiting</b> is ready for collection until 2026-12-24.",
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
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 21, 0, 0, TimeSpan.FromHours(8)), bot.NextRunAt(Now, MinioasisBot.ReminderHour));
        Assert.Equal(
            new DateTimeOffset(2026, 12, 18, 21, 0, 0, TimeSpan.FromHours(8)),
            bot.NextRunAt(new DateTimeOffset(2026, 12, 17, 21, 0, 0, TimeSpan.FromHours(8)), MinioasisBot.ReminderHour));
    }

    [Fact]
    public void The_morning_notices_run_at_07_00_in_the_library_time_zone()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 7, 0, 0, TimeSpan.FromHours(8)), bot.NextRunAt(Now, MinioasisBot.MorningHour));
        Assert.Equal(
            new DateTimeOffset(2026, 12, 17, 7, 0, 0, TimeSpan.FromHours(8)),
            bot.NextRunAt(new DateTimeOffset(2026, 12, 17, 6, 59, 0, TimeSpan.FromHours(8)), MinioasisBot.MorningHour));
    }

    [Fact]
    public async Task The_running_bot_sends_the_notices_of_staff_actions_and_the_morning_notices_at_07_00()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        koha.Ready.Add(Ready(1, 1, "Dune"));
        using var database = TestTelegramDatabase.Setup();
        using var running = NewBot(
            new RunningClock(new DateTimeOffset(2026, 12, 17, 6, 59, 59, 500, TimeSpan.FromHours(8))),
            database: database);

        await database.StartAsync(TestContext.Current.CancellationToken);
        await running.StartAsync(TestContext.Current.CancellationToken);
        notices.Send([new PatronNotice.CheckedIn(Patron(1), null, "Dune")]);
        await WaitForAsync(() => telegram.TextsTo(11).Count >= 2);
        await running.StopAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Contains("Checked in: <b>Dune</b>.", telegram.TextsTo(11));
        Assert.Contains("Your reservation <b>Dune</b> is ready for collection until 2026-12-24.", telegram.TextsTo(11));
    }

    [Fact]
    public async Task Registration_whose_link_cannot_be_saved_says_so_and_registers_nothing()
    {
        koha.Patrons.Add(FakeKoha.Patron(77, "415", "0124444333"));
        await TestTelegramDatabase.ExecuteAsync(
            "CREATE TRIGGER refuse BEFORE INSERT ON telegram_chat FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'disk full'");

        await SendAsync(10, "reg#0415#0124444333");

        Assert.Equal([MinioasisBot.RegistrationNotSaved], telegram.TextsTo(10));
        Assert.Null(await chats.FindAsync(10, CancellationToken.None));
    }

    [Theory]
    [InlineData("/due")]
    [InlineData("/help")]
    public async Task Rule_062_9_a_command_while_MariaDB_does_not_answer_says_that_the_library_system_is_not_available(string command)
    {
        using var withoutDatabase = NewBot(new FixedClock(Now), store: TestTelegramDatabase.UnreachableStore());

        await withoutDatabase.HandleUpdateAsync(
            new Update { Id = 1, Message = new Message { Id = 1, Chat = new Chat { Id = 10 }, Text = command } },
            CancellationToken.None);

        Assert.Equal([MinioasisBot.Unavailable], telegram.TextsTo(10));
    }

    [Fact]
    public async Task Rule_062_9_the_bot_starts_once_MariaDB_answers()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        using var database = TestTelegramDatabase.Setup();
        using var running = NewBot(new RunningClock(Now), database: database);
        notices.Send([new PatronNotice.CheckedIn(Patron(1), null, "Dune")]);

        await running.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.Empty(telegram.Calls);
        await database.StartAsync(TestContext.Current.CancellationToken);
        await WaitForAsync(() => telegram.TextsTo(11).Count == 1);
        await running.StopAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(["Checked in: <b>Dune</b>."], telegram.TextsTo(11));
    }

    [Fact]
    public async Task Rule_062_8_after_a_removal_the_chat_gets_no_notice_or_reminder_and_its_next_command_asks_to_register()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        koha.Patrons.Add(FakeKoha.Patron(77, "415", "0124444333"));
        koha.Loans[77] = [FakeKoha.Loan(1, "Dune", At(Today.AddDays(1)))];
        PatronNotice[] checkedIn = [new PatronNotice.CheckedIn(Patron(77), null, "Dune")];

        // The chat uses each path once before the removal, so that a bot that remembers the link fails the test.
        await SendAsync(10, "/due");
        await bot.SendNoticesAsync(checkedIn, CancellationToken.None);
        await bot.SendRemindersAsync(Today, CancellationToken.None);
        var before = telegram.TextsTo(10);
        Assert.Equal(3, before.Count);
        Assert.DoesNotContain(MinioasisBot.MemberNotFound, before);

        await chats.RemoveAsync(10, CancellationToken.None);
        await bot.SendRemindersAsync(Today, CancellationToken.None);
        await bot.SendNoticesAsync(checkedIn, CancellationToken.None);
        Assert.Equal(before, telegram.TextsTo(10));
        await SendAsync(10, "/due");
        await SendAsync(10, "reg#0415#0124444333");

        Assert.Equal([.. before, MinioasisBot.MemberNotFound, MinioasisBot.RegistrationSuccessful], telegram.TextsTo(10));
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

    [Fact]
    public async Task Step_13_a_notice_reaches_every_chat_of_its_patron_whatever_the_reminder_setting()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        await chats.AddAsync(12, 1, Now, CancellationToken.None);
        await chats.SetReminderAsync(12, false, CancellationToken.None);
        await chats.AddAsync(13, 1, Now, CancellationToken.None);
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        telegram.Refused.Add(11);

        await bot.SendNoticesAsync(
            [
                new PatronNotice.CheckedOut(Patron(1), "1", "<i>Fish</i> & Chips", new DateOnly(2026, 12, 31)),
                new PatronNotice.CheckedIn(Patron(2), null, "Dune"),
                new PatronNotice.CheckedIn(Patron(3), null, "Not registered"),
            ],
            CancellationToken.None);

        const string CheckedOut = "Checked out: <b>&lt;i&gt;Fish&lt;/i&gt; &amp; Chips</b>. Due 2026-12-31.";
        Assert.Equal([CheckedOut], telegram.TextsTo(12));
        Assert.Equal([CheckedOut], telegram.TextsTo(13));
        Assert.Equal(["Checked in: <b>Dune</b>."], telegram.TextsTo(21));
        Assert.Equal(new HashSet<long> { 11, 12, 13, 21 }, telegram.Recipients);
    }

    [Fact]
    public async Task Step_13_the_texts_of_the_notices_that_need_no_read()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);

        await bot.SendNoticesAsync(
            [
                new PatronNotice.CheckedOut(Patron(1), null, null, new DateOnly(2026, 12, 31)),
                new PatronNotice.ReadyForCollection(Patron(1), null, Title(5), "Dune", new DateOnly(2026, 12, 24)),
                new PatronNotice.ReservationCancelled(Patron(1), "Dune"),
                new PatronNotice.ReservationPlaced(Patron(1), null, "Dune", 3),
                new PatronNotice.ReservationPlaced(Patron(1), null, "Dune", null),
                new PatronNotice.FinesPaid(Patron(1), null, 5m),
                new PatronNotice.ChargeWaived(Patron(1), null, "overdue", 1.5m),
                new PatronNotice.ChargeWaived(Patron(1), null, "membership_renewal", 30m),
                new PatronNotice.MembershipRenewed(Patron(1), 100m, new DateOnly(2027, 12, 16), null),
                new PatronNotice.MembershipRenewed(Patron(1), 50m, new DateOnly(2027, 12, 16), 30m),
                new PatronNotice.MembershipUpgraded(Patron(1), "Gold <A>", 27.4m, new DateOnly(2027, 6, 29)),
            ],
            CancellationToken.None);

        Assert.Equal(
            [
                "Checked out. Due 2026-12-31.",
                "Your reservation <b>Dune</b> is ready for collection until 2026-12-24.",
                "Your reservation <b>Dune</b> was cancelled.",
                "Reserved: <b>Dune</b>. You are number 3 in the queue.",
                "Reserved: <b>Dune</b>.",
                "Payment received: 5.00. Thank you.",
                "Waived: Overdue fine, 1.50.",
                "Waived: Membership renewal fee, 30.00.",
                "Membership renewed. Fee paid: 100.00. Your membership now expires on 2027-12-16.",
                "Welcome back. Paid: fee 50.00 and deposit 30.00. Your membership expires on 2027-12-16.",
                "Membership changed to Gold &lt;A&gt;. Fee paid: 27.40. Your membership expires on 2027-06-29.",
            ],
            telegram.TextsTo(11));
        Assert.Equal(0, koha.TitleReservationReads);
    }

    [Theory]
    [InlineData(TerminationReason.DepositWithdrawn, 50, 12.5, null, "Your membership has ended. Your deposit of 50.00 paid fines of 12.50, and 37.50 was handed back to you.")]
    [InlineData(TerminationReason.DepositWithdrawn, 50, 0, null, "Your membership has ended. Your deposit of 50.00 was handed back to you.")]
    [InlineData(TerminationReason.DepositWithdrawn, 50, 50, null, "Your membership has ended. Your deposit of 50.00 paid fines of 50.00.")]
    [InlineData(TerminationReason.DepositWithdrawn, 50, 60, null, "Your membership has ended. Your deposit of 50.00 paid part of your fines of 60.00, and you paid the remaining 10.00.")]
    [InlineData(TerminationReason.DepositWithdrawn, 0, 0, null, "Your membership has ended.")]
    [InlineData(TerminationReason.DepositDonated, 50, 12.5, 20.0, "Your membership has ended. Your deposit of 50.00 paid fines of 12.50. You donated 20.00 to the library, and 17.50 was handed back to you. Thank you.")]
    [InlineData(TerminationReason.DepositDonated, 50, 0, 20.0, "Your membership has ended. You donated 20.00 to the library, and 30.00 was handed back to you. Thank you.")]
    [InlineData(TerminationReason.DepositDonated, 50, 12.5, 37.5, "Your membership has ended. Your deposit of 50.00 paid fines of 12.50. You donated 37.50 to the library. Thank you.")]
    [InlineData(TerminationReason.RulesBroken, 50, 12.5, null, "Your membership has ended. The library keeps your deposit of 50.00, and fines of 12.50 are still owed.")]
    [InlineData(TerminationReason.RulesBroken, 50, 0, null, "Your membership has ended. The library keeps your deposit of 50.00.")]
    public void Step_13_the_notice_of_an_ended_membership_leaves_out_fines_of_0_and_0_handed_back(
        TerminationReason reason,
        double deposit,
        double owed,
        double? donated,
        string expected)
    {
        var ended = new PatronNotice.MembershipEnded(Patron(1), null, reason, (decimal)deposit, (decimal)owed, (decimal?)donated);

        Assert.Equal(expected, MinioasisBot.EndedText(ended));
    }

    [Theory]
    [InlineData("overdue", "Overdue fine")]
    [InlineData("lost", "Lost book")]
    [InlineData("enrolment", "Enrolment fee")]
    [InlineData("membership_renewal", "Membership renewal fee")]
    [InlineData("membership_upgrade", "Membership upgrade fee")]
    [InlineData("payment_reversed", "Payment reversed")]
    [InlineData("waiver_reversed", "Waiver reversed")]
    [InlineData("processing", "Processing fee")]
    [InlineData("rental", "Rental fee")]
    [InlineData("other", "Other charge")]
    public async Task Step_13_the_waiver_notice_names_each_charge_as_the_Fines_tab_does(string kind, string name)
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);

        await bot.SendNoticesAsync([new PatronNotice.ChargeWaived(Patron(1), null, kind, 2m)], CancellationToken.None);

        Assert.Equal([$"Waived: {name}, 2.00."], telegram.TextsTo(11));
    }

    [Fact]
    public async Task Step_13_the_ready_notice_takes_the_last_day_from_the_patrons_own_ready_reservation_or_leaves_it_out()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        koha.TitleReservations[5] =
        [
            Stored(9, 2, "Dune", Today, "W", 0, Today.AddDays(3)),
            Stored(10, 1, "Dune", Today, "W", 0, Today.AddDays(7)),
        ];
        koha.TitleReservations[6] = [Stored(11, 1, "Emma", Today, "W", 0, lastDay: null)];

        await bot.SendNoticesAsync(
            [
                new PatronNotice.ReadyForCollection(Patron(1), null, Title(5), "Dune", null),
                new PatronNotice.ReadyForCollection(Patron(1), null, Title(6), "Emma", null),
            ],
            CancellationToken.None);

        Assert.Equal(
            [
                "Your reservation <b>Dune</b> is ready for collection until 2026-12-24.",
                "Your reservation <b>Emma</b> is ready for collection.",
            ],
            telegram.TextsTo(11));
    }

    [Fact]
    public async Task Step_13_a_check_in_that_sets_a_book_aside_reads_the_last_day_and_the_new_places_once()
    {
        foreach (var (chat, patron) in new[] { (11L, 1), (21L, 2), (31L, 3), (41L, 4) })
        {
            await chats.AddAsync(chat, patron, Now, CancellationToken.None);
        }

        koha.TitleReservations[5] =
        [
            Stored(10, 1, "Dune", Today, "W", 0, Today.AddDays(7)),
            Stored(11, 4, "Dune", Today, null, 1, null) with { Suspended = true },
            Stored(12, 2, "Dune", Today, null, 2, null),
            Stored(13, 3, "Dune", Today, null, 3, null),
        ];

        await bot.SendNoticesAsync(
            [
                new PatronNotice.ReadyForCollection(Patron(1), "1", Title(5), "Dune", null),
                new PatronNotice.QueueMoved(Title(5), "Dune", null, null),
            ],
            CancellationToken.None);

        Assert.Equal(["Your reservation <b>Dune</b> is ready for collection until 2026-12-24."], telegram.TextsTo(11));
        Assert.Equal(["Your reservation <b>Dune</b>: you are now number 2 in the queue."], telegram.TextsTo(21));
        Assert.Equal(["Your reservation <b>Dune</b>: you are now number 3 in the queue."], telegram.TextsTo(31));
        Assert.Empty(telegram.TextsTo(41));
        Assert.Equal(1, koha.TitleReservationReads);
    }

    [Fact]
    public async Task Step_13_check_out_anyway_tells_the_patron_whose_book_it_was_and_those_who_moved_down()
    {
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        await chats.AddAsync(31, 3, Now, CancellationToken.None);
        koha.TitleReservations[5] = [Stored(7, 2, "Dune", Today, null, 1, null), Stored(8, 3, "Dune", Today, null, 2, null)];

        await bot.SendNoticesAsync(
            [
                new PatronNotice.NoLongerReady(Reservation(7), Title(5), Title: null),
                new PatronNotice.QueueMoved(Title(5), Title: null, FromPlace: 2, ToPlace: null),
            ],
            CancellationToken.None);

        // The notice holds no title, as after "Set aside", so the title comes from the read: the fake's "Title".
        Assert.Equal(["Your reservation <b>Title</b> is no longer ready for collection. You are number 1 in the queue."], telegram.TextsTo(21));
        Assert.Equal(["Your reservation <b>Title</b>: you are now number 2 in the queue."], telegram.TextsTo(31));
    }

    [Fact]
    public async Task Part_5_when_the_reservations_cannot_be_read_only_the_notices_that_need_them_are_left_out()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        koha.TitleReservationsFail = true;

        await bot.SendNoticesAsync(
            [
                new PatronNotice.CheckedIn(Patron(1), null, "Dune"),
                new PatronNotice.ReadyForCollection(Patron(2), null, Title(5), "Dune", null),
                new PatronNotice.QueueMoved(Title(5), "Dune", null, null),
            ],
            CancellationToken.None);

        Assert.Equal(["Checked in: <b>Dune</b>."], telegram.TextsTo(11));
        Assert.Empty(telegram.TextsTo(21));
    }

    [Fact]
    public async Task Step_14_the_morning_run_announces_the_books_set_aside_today_and_the_new_places_behind_them()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        await chats.AddAsync(21, 2, Now, CancellationToken.None);
        await chats.AddAsync(31, 3, Now, CancellationToken.None);
        koha.Ready.Add(Ready(1, 1, "Dune"));
        koha.Ready.Add(Ready(2, 2, "Set aside yesterday") with
        {
            ReadySince = Today.AddDays(-1),
            TitleId = 6
        });
        koha.TitleReservations[5] = [Stored(20, 3, "Dune", Today, null, 1, null), Stored(21, 4, "Dune", Today, null, 2, null)];

        await bot.SendMorningNoticesAsync(Today, CancellationToken.None);

        Assert.Equal(["Your reservation <b>Dune</b> is ready for collection until 2026-12-24."], telegram.TextsTo(11));
        Assert.Empty(telegram.TextsTo(21));
        Assert.Equal(["Your reservation <b>Dune</b>: you are now number 1 in the queue."], telegram.TextsTo(31));
        Assert.Equal(1, koha.TitleReservationReads);
    }

    [Fact]
    public async Task Step_14_two_copies_of_one_title_set_aside_overnight_move_each_waiting_patron_once()
    {
        await chats.AddAsync(31, 3, Now, CancellationToken.None);
        koha.Ready.Add(Ready(1, 1, "Dune"));
        koha.Ready.Add(Ready(2, 2, "Dune"));
        koha.TitleReservations[5] = [Stored(20, 3, "Dune", Today, null, 1, null)];

        await bot.SendMorningNoticesAsync(Today, CancellationToken.None);

        Assert.Equal(["Your reservation <b>Dune</b>: you are now number 1 in the queue."], telegram.TextsTo(31));
    }

    [Fact]
    public async Task Part_5_an_unexpected_failure_of_the_morning_run_is_caught_and_sends_nothing()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        koha.Ready.Add(Ready(1, 1, "Dune"));
        koha.Throws = new InvalidOperationException("An unknown outcome.");

        await bot.SendMorningNoticesAsync(Today, CancellationToken.None);

        Assert.Empty(telegram.Calls);
    }

    [Fact]
    public async Task Part_5_a_morning_run_while_Koha_is_unavailable_sends_nothing()
    {
        await chats.AddAsync(11, 1, Now, CancellationToken.None);
        koha.Ready.Add(Ready(1, 1, "Dune"));
        koha.Unavailable = true;

        await bot.SendMorningNoticesAsync(Today, CancellationToken.None);

        Assert.Empty(telegram.Calls);
    }

    [Fact]
    public async Task Step_13_a_reservation_that_staff_place_reaches_the_patron_through_the_port_but_one_placed_in_the_bot_does_not()
    {
        await chats.AddAsync(10, 77, Now, CancellationToken.None);
        using var stop = new CancellationTokenSource();
        var sending = bot.SendQueuedNoticesAsync(stop.Token);

        await PressAsync(10, 3, "reserve:5");
        await using (var scope = provider.CreateAsyncScope())
        {
            var placed = await scope.ServiceProvider.GetRequiredService<PlaceReservationUseCase>()
                .ExecuteAsync(new PlaceReservationRequest("77", "6"), CancellationToken.None);
            Assert.True(placed.IsSuccess);
        }

        await WaitForAsync(() => telegram.TextsTo(10).Count == 2);
        await stop.CancelAsync();
        await sending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(
            ["Reserved. You are number 1 in the queue. /reservation", "Reserved: <b>Title</b>. You are number 1 in the queue."],
            telegram.TextsTo(10));
    }

    /// <summary>Waits until <paramref name="condition"/> holds, and fails the test after five seconds (TS-007).</summary>
    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not hold within five seconds.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private MinioasisBot NewBot(TimeProvider clock, TelegramChatStore? store = null, TelegramDatabaseSetup? database = null) =>
        new(
            new TelegramBotClient(new TelegramBotClientOptions("123:test"), new HttpClient(telegram)),
            store ?? chats,
            database ?? TestTelegramDatabase.Setup(),
            notices,
            provider.GetRequiredService<IServiceScopeFactory>(),
            new LibraryCalendar(clock, LibraryTimeZone),
            clock,
            3,
            NullLogger<MinioasisBot>.Instance);

    private static PatronId Patron(int value) => PatronId.TryCreate(value, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(value));

    private static TitleId Title(int value) => TitleId.TryCreate(value, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(value));

    private static ReservationId Reservation(int value) =>
        ReservationId.TryCreate(value, out var reservationId) ? reservationId : throw new ArgumentOutOfRangeException(nameof(value));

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

    /// <summary>A clock that starts at <paramref name="start"/> and runs at the real pace, so that the bot's waits end.</summary>
    private sealed class RunningClock(DateTimeOffset start) : TimeProvider
    {
        private readonly long started = Stopwatch.GetTimestamp();

        public override DateTimeOffset GetUtcNow() => start.ToUniversalTime() + Stopwatch.GetElapsedTime(started);
    }
}
