using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Models;
using MySqlConnector;
using System.Globalization;

namespace Minioasis.Telegram;

/// <summary>
/// The links between Telegram chats and patrons, in the table <c>telegram_chat</c> of a dedicated MariaDB (brief 062,
/// decisions 1 and 3). One chat is linked to one patron; a patron may be linked from several chats (brief 038, rule 2).
/// Every SQL statement of Minioasis is here. A failure of MariaDB, a timeout included, is thrown as
/// <see cref="MySqlException"/>, whose message never holds the password.
/// </summary>
internal sealed class TelegramChatStore(string host, ushort port, string password)
{
    /// <summary>The name of the database and of its user (brief 062, decision 3).</summary>
    public const string DatabaseName = "minioasis_telegram";

    /// <summary>
    /// The timeouts are short, so that staff and patrons are not left waiting when MariaDB does not answer. Each call
    /// opens its own connection: the calls are few, and a connection that MariaDB closed in the meantime is never reused.
    /// </summary>
    private readonly string connectionString = new MySqlConnectionStringBuilder
    {
        Server = host,
        Port = port,
        Database = DatabaseName,
        UserID = DatabaseName,
        Password = password,
        ConnectionTimeout = 3,
        DefaultCommandTimeout = 5,
        DateTimeKind = MySqlDateTimeKind.Utc,
        Pooling = false,
    }.ConnectionString;

    /// <summary>Creates the table when the database does not hold it.</summary>
    public Task CreateAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS telegram_chat (
                chat_id BIGINT NOT NULL PRIMARY KEY,
                patron_id INT NOT NULL,
                reminder BOOLEAN NOT NULL DEFAULT TRUE,
                registered_at DATETIME NOT NULL,
                INDEX (patron_id)
            )
            """,
            cancellationToken);

    /// <summary>The link of <paramref name="chatId"/>, or <c>null</c> when the chat is not registered.</summary>
    public async Task<Chat?> FindAsync(long chatId, CancellationToken cancellationToken)
    {
        var found = await ReadAsync(
            "SELECT chat_id, patron_id, reminder FROM telegram_chat WHERE chat_id = @chat_id",
            cancellationToken,
            ("@chat_id", chatId));
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>Every link, in the order of the chat ids.</summary>
    public Task<IReadOnlyList<Chat>> ListAsync(CancellationToken cancellationToken) =>
        ReadAsync("SELECT chat_id, patron_id, reminder FROM telegram_chat ORDER BY chat_id", cancellationToken);

    /// <summary>
    /// One page of the links that <paramref name="filter"/> finds, or of every link when it is <c>null</c>, and the
    /// number of all of them (brief 062, rules 3 and 4). Both are read in one transaction, so that a registration in
    /// between cannot make them disagree.
    /// </summary>
    public async Task<ListedPage<TelegramLink>> ListPageAsync(TelegramLinkFilter? filter, ListPage page, CancellationToken cancellationToken)
    {
        // A comparison with NULL is never true, so a part of the filter that is null finds nothing.
        const string Matches = "FROM telegram_chat WHERE @every OR chat_id = @chat_id OR patron_id = @patron_id";
        (string, object?)[] parameters =
        [
            ("@every", filter is null),
            ("@chat_id", filter?.ChatId),
            ("@patron_id", filter?.PatronNumber),
            ("@size", page.Size),
            ("@skipped", (page.Number - 1L) * page.Size),
        ];

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var count = Command(connection, $"SELECT COUNT(*) {Matches}", parameters);
        count.Transaction = transaction;
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);

        await using var select = Command(
            connection,
            $"""
            SELECT chat_id, patron_id, reminder, registered_at {Matches}
            ORDER BY registered_at DESC, chat_id
            LIMIT @size OFFSET @skipped
            """,
            parameters);
        select.Transaction = transaction;
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        var links = new List<TelegramLink>();
        while (await reader.ReadAsync(cancellationToken))
        {
            links.Add(new TelegramLink(reader.GetInt64(0), reader.GetInt32(1), reader.GetBoolean(2), reader.GetDateTime(3)));
        }

        return new ListedPage<TelegramLink>(total, links);
    }

    /// <summary>Links the chat to the patron, with the reminder switched on. Fails when the chat is already linked.</summary>
    public Task AddAsync(long chatId, int patronId, DateTimeOffset registeredAt, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "INSERT INTO telegram_chat (chat_id, patron_id, reminder, registered_at) VALUES (@chat_id, @patron_id, TRUE, @registered_at)",
            cancellationToken,
            ("@chat_id", chatId),
            ("@patron_id", patronId),
            ("@registered_at", registeredAt.UtcDateTime));

    /// <summary>Switches the daily loan reminder of the chat on or off.</summary>
    public Task SetReminderAsync(long chatId, bool reminder, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "UPDATE telegram_chat SET reminder = @reminder WHERE chat_id = @chat_id",
            cancellationToken,
            ("@reminder", reminder),
            ("@chat_id", chatId));

    /// <summary>
    /// Deletes the link of the chat, and returns the number of its patron, or <c>null</c> when the chat is not
    /// registered (brief 062, rule 6).
    /// </summary>
    public async Task<int?> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(
            connection,
            "DELETE FROM telegram_chat WHERE chat_id = @chat_id RETURNING patron_id",
            ("@chat_id", chatId));
        return (int?)await command.ExecuteScalarAsync(cancellationToken);
    }

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<Chat>> ReadAsync(
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = Command(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var chats = new List<Chat>();
        while (await reader.ReadAsync(cancellationToken))
        {
            chats.Add(new Chat(reader.GetInt64(0), reader.GetInt32(1), reader.GetBoolean(2)));
        }

        return chats;
    }

    private static MySqlCommand Command(MySqlConnection connection, string sql, params (string Name, object? Value)[] parameters)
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
