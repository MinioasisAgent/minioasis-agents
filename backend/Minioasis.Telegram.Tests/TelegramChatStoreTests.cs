using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Telegram.Tests.TestDoubles;
using MySqlConnector;
using Xunit;

namespace Minioasis.Telegram.Tests;

[Collection(TelegramDatabaseCollection.Name)]
public sealed class TelegramChatStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly TelegramChatStore store = TestTelegramDatabase.Store();

    public async ValueTask InitializeAsync() => await TestTelegramDatabase.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Links_survive_a_new_store_on_the_same_database()
    {
        await store.AddAsync(-1001234567890123, 77, Noon, Cancellation);
        await store.AddAsync(5, 78, Noon, Cancellation);
        await store.SetReminderAsync(5, false, Cancellation);

        var second = TestTelegramDatabase.Store();
        await second.CreateAsync(Cancellation);

        Assert.Equal(
            [new TelegramChatStore.Chat(-1001234567890123, 77, true), new TelegramChatStore.Chat(5, 78, false)],
            await second.ListAsync(Cancellation));
        Assert.Equal(new TelegramChatStore.Chat(5, 78, false), await second.FindAsync(5, Cancellation));
        Assert.Null(await second.FindAsync(6, Cancellation));
        await Assert.ThrowsAsync<MySqlException>(() => second.AddAsync(5, 99, Noon, Cancellation));
    }

    /// <summary>
    /// The statement with which the maintainer inserts a link by hand (<c>docs/deploying.md</c>): it needs no reminder,
    /// and <c>UTC_TIMESTAMP()</c> is read as the same moment that the bot writes.
    /// </summary>
    [Fact]
    public async Task Decision_062_3_the_table_has_the_columns_of_the_brief_and_holds_utc()
    {
        await TestTelegramDatabase.ExecuteAsync("INSERT INTO telegram_chat (chat_id, patron_id, registered_at) VALUES (5, 51, UTC_TIMESTAMP())");

        var link = Assert.Single((await ListAsync()).Entries);

        Assert.Equal((5, 51, true), (link.ChatId, link.PatronNumber, link.Reminder));
        Assert.Equal(TimeSpan.Zero, link.RegisteredAt.Offset);
        Assert.InRange(link.RegisteredAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(
            "chat_id bigint(20) NO PRI, patron_id int(11) NO MUL, reminder tinyint(1) NO , registered_at datetime NO ",
            await TestTelegramDatabase.ExecuteAsync(
                """
                SELECT GROUP_CONCAT(column_name, ' ', column_type, ' ', is_nullable, ' ', column_key ORDER BY ordinal_position SEPARATOR ', ')
                FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'telegram_chat'
                """));
    }

    [Fact]
    public async Task Rule_062_4_links_are_ordered_by_registration_newest_first_then_by_chat_id_and_paged_and_counted()
    {
        await store.AddAsync(30, 1, Noon, Cancellation);
        await store.AddAsync(10, 2, Noon, Cancellation);
        await store.AddAsync(-20, 3, Noon, Cancellation);
        await store.AddAsync(99, 4, Noon.AddSeconds(-1), Cancellation);
        await store.AddAsync(50, 5, new DateTimeOffset(2026, 12, 20, 20, 0, 1, TimeSpan.FromHours(8)), Cancellation);

        var first = await ListAsync(page: 1, size: 2);
        var second = await ListAsync(page: 2, size: 2);
        var last = await ListAsync(page: 3, size: 2);
        var past = await ListAsync(page: int.MaxValue, size: 100);

        Assert.Equal([50, -20], first.Entries.Select(link => link.ChatId));
        Assert.Equal([10, 30], second.Entries.Select(link => link.ChatId));
        Assert.Equal([99], last.Entries.Select(link => link.ChatId));
        Assert.Empty(past.Entries);
        Assert.Equal([5, 5, 5, 5], new[] { first, second, last, past }.Select(page => page.Total));
        Assert.Equal(Noon.AddSeconds(1), first.Entries[0].RegisteredAt);
    }

    [Theory]
    [InlineData(415L, null, new long[] { 415 })]
    [InlineData(null, 77, new long[] { 1, 2 })]
    [InlineData(415L, 77, new long[] { 1, 2, 415 })]
    [InlineData(1L, 77, new long[] { 1, 2 })]
    [InlineData(9L, 99, new long[] { })]
    [InlineData(null, null, new long[] { })]
    public async Task Rule_062_3_a_filter_finds_the_chat_and_the_chats_of_the_patron_and_counts_only_them(long? chatId, int? patronNumber, long[] expected)
    {
        await store.AddAsync(1, 77, Noon, Cancellation);
        await store.AddAsync(2, 77, Noon, Cancellation);
        await store.AddAsync(415, 78, Noon, Cancellation);
        await store.AddAsync(77, 79, Noon, Cancellation);

        var found = await ListAsync(new TelegramLinkFilter(chatId, patronNumber));

        Assert.Equal(expected, found.Entries.Select(link => link.ChatId));
        Assert.Equal(expected.Length, found.Total);
    }

    [Fact]
    public async Task Rule_062_6_a_removal_deletes_only_the_link_of_the_chat_and_returns_its_patron()
    {
        await store.AddAsync(10, 77, Noon, Cancellation);
        await store.AddAsync(11, 77, Noon, Cancellation);
        await store.AddAsync(-10, 78, Noon, Cancellation);

        Assert.Equal(77, await store.RemoveAsync(10, Cancellation));

        Assert.Equal([-10, 11], (await store.ListAsync(Cancellation)).Select(chat => chat.ChatId));
        Assert.Null(await store.RemoveAsync(10, Cancellation));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private Task<ListedPage<TelegramLink>> ListAsync(TelegramLinkFilter? filter = null, int page = 1, int size = 20) =>
        store.ListPageAsync(
            filter,
            ListPage.TryCreate(page, size, out var listPage) ? listPage : throw new ArgumentOutOfRangeException(nameof(page)),
            Cancellation);
}
