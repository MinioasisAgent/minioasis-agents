using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// The throwaway MariaDB that <c>scripts/test-telegram-db.sh</c> starts for these tests (TS-004, TS-008). Its address and
/// password are the throwaway values of that script; they protect nothing. A test that needs the database fails when it
/// is not running: no test skips itself (brief 062, decision 7).
/// </summary>
internal static class TestTelegramDatabase
{
    public const string Host = "127.0.0.1";
    public const ushort Port = 5307;
    public const string Password = "minioasis-test-telegram-db-password";

    public static TelegramChatStore Store() => new(Host, Port, Password);

    /// <summary>A store whose database does not answer, because nothing listens on port 1.</summary>
    public static TelegramChatStore UnreachableStore() => new(Host, 1, Password);

    /// <summary>The setup of <see cref="Store"/>, which has run when a test starts it.</summary>
    public static TelegramDatabaseSetup Setup(TimeProvider? timeProvider = null) =>
        new(Store(), timeProvider ?? TimeProvider.System, NullLogger<TelegramDatabaseSetup>.Instance);

    /// <summary>Gives the test an empty table, so that it sees nothing of the tests before it.</summary>
    public static async Task ResetAsync()
    {
        await ExecuteAsync("DROP TABLE IF EXISTS telegram_chat");
        await Store().CreateAsync(CancellationToken.None);
    }

    /// <summary>Runs SQL of the test itself, outside the store. Creates the database first when a test dropped it.</summary>
    public static async Task<object?> ExecuteAsync(string sql)
    {
        await using var connection = new MySqlConnection(
            $"Server={Host};Port={Port};User ID={TelegramChatStore.DatabaseName};Password={Password};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE IF NOT EXISTS {TelegramChatStore.DatabaseName}; USE {TelegramChatStore.DatabaseName}; {sql}";
        return await command.ExecuteScalarAsync();
    }
}
