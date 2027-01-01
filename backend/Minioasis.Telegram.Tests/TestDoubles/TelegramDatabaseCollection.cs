using Xunit;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// The tests that use the one throwaway MariaDB run one at a time, because each of them starts with an empty table.
/// </summary>
[CollectionDefinition(Name)]
public sealed class TelegramDatabaseCollection
{
    public const string Name = "Throwaway MariaDB";
}
