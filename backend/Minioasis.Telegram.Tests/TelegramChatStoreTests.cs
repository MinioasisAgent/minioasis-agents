using Microsoft.Data.Sqlite;
using Xunit;

namespace Minioasis.Telegram.Tests;

public sealed class TelegramChatStoreTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("minioasis-telegram-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task Links_survive_a_new_store_on_the_same_file()
    {
        var path = Path.Combine(folder, "telegram.db");
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = new TelegramChatStore(path);
        await first.CreateAsync(cancellationToken);
        await first.AddAsync(-1001234567890123, 77, DateTimeOffset.UnixEpoch, cancellationToken);
        await first.AddAsync(5, 78, DateTimeOffset.UnixEpoch, cancellationToken);
        await first.SetReminderAsync(5, false, cancellationToken);

        var second = new TelegramChatStore(path);
        await second.CreateAsync(cancellationToken);

        Assert.Equal(
            [new TelegramChatStore.Chat(-1001234567890123, 77, true), new TelegramChatStore.Chat(5, 78, false)],
            await second.ListAsync(cancellationToken));
        Assert.Null(await second.FindAsync(6, cancellationToken));
        await Assert.ThrowsAsync<SqliteException>(() => second.AddAsync(5, 99, DateTimeOffset.UnixEpoch, cancellationToken));
    }
}
