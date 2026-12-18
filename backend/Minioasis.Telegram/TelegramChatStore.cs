using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Minioasis.Telegram;

/// <summary>
/// The links between Telegram chats and patrons, in the table <c>telegram_chat</c> of one SQLite file (brief 038,
/// decisions 3 and 4). One chat is linked to one patron; a patron may be linked from several chats (rule 2).
/// </summary>
internal sealed class TelegramChatStore(string path)
{
    private readonly string connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false,
    }.ToString();

    /// <summary>Creates the table when the file is new.</summary>
    public Task CreateAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS telegram_chat (
                chat_id INTEGER PRIMARY KEY,
                patron_id INTEGER NOT NULL,
                reminder INTEGER NOT NULL DEFAULT 1,
                registered_at TEXT NOT NULL
            )
            """,
            cancellationToken);

    /// <summary>The link of <paramref name="chatId"/>, or <c>null</c> when the chat is not registered.</summary>
    public async Task<Chat?> FindAsync(long chatId, CancellationToken cancellationToken)
    {
        var found = await ReadAsync(
            "SELECT chat_id, patron_id, reminder FROM telegram_chat WHERE chat_id = $chat_id",
            cancellationToken,
            ("$chat_id", chatId));
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>Every link, in the order of the chat ids.</summary>
    public Task<IReadOnlyList<Chat>> ListAsync(CancellationToken cancellationToken) =>
        ReadAsync("SELECT chat_id, patron_id, reminder FROM telegram_chat ORDER BY chat_id", cancellationToken);

    /// <summary>Links the chat to the patron, with the reminder switched on. Fails when the chat is already linked.</summary>
    public Task AddAsync(long chatId, int patronId, DateTimeOffset registeredAt, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "INSERT INTO telegram_chat (chat_id, patron_id, reminder, registered_at) VALUES ($chat_id, $patron_id, 1, $registered_at)",
            cancellationToken,
            ("$chat_id", chatId),
            ("$patron_id", patronId),
            ("$registered_at", registeredAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)));

    /// <summary>Switches the daily loan reminder of the chat on or off.</summary>
    public Task SetReminderAsync(long chatId, bool reminder, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "UPDATE telegram_chat SET reminder = $reminder WHERE chat_id = $chat_id",
            cancellationToken,
            ("$reminder", reminder ? 1 : 0),
            ("$chat_id", chatId));

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<Chat>> ReadAsync(
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var chats = new List<Chat>();
        while (await reader.ReadAsync(cancellationToken))
        {
            chats.Add(new Chat(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt64(2) != 0));
        }

        return chats;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    /// <summary>One chat's link: the chat, the patron's Koha number, and whether the daily loan reminder is on.</summary>
    public sealed record Chat(long ChatId, int PatronId, bool Reminder);
}
