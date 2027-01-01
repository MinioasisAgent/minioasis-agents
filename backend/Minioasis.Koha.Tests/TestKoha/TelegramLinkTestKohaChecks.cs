using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.Responses;
using Minioasis.Application.TelegramLinks.UseCases;
using Minioasis.Telegram;
using MySqlConnector;
using System.Globalization;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 062, part 3, "Test Koha check", against the test Koha (TS-013) and the throwaway MariaDB of
/// <c>scripts/test-telegram-db.sh</c>, which must run. It creates a patron and two links, one of that patron and one with
/// a patron number that Koha does not hold, and removes them afterwards. It skips itself when the five
/// MINIOASIS_TEST_KOHA_* variables are absent. The tests of Minioasis.Telegram empty the same table, so run the test Koha
/// checks alone, as <c>docs/running.md</c> describes.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class TelegramLinkTestKohaChecks
{
    /// <summary>The address and the throwaway password of <c>scripts/test-telegram-db.sh</c>, which protects nothing.</summary>
    private const string DatabaseAddress = "127.0.0.1:5307";
    private const string DatabasePassword = "minioasis-test-telegram-db-password";

    /// <summary>A patron number that the test Koha does not have: the largest valid one.</summary>
    private const int AbsentPatronNumber = int.MaxValue;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(60);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Brief_062_the_list_names_the_patron_of_each_link_and_a_card_number_with_a_leading_zero_finds_only_its_link()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patronId = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var patron = await patrons.GetAsync(patronId);
        var cardNumber = patron.GetProperty("cardnumber").GetString()!;

        // Chat IDs of groups, which no card number equals.
        var known = -Random.Shared.NextInt64(1_000_000_000_000, 2_000_000_000_000);
        var unknown = known - 1;
        await using var database = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddTelegram(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [TelegramServiceCollectionExtensions.DatabaseAddressSetting] = DatabaseAddress,
                    [TelegramServiceCollectionExtensions.DatabasePasswordSetting] = DatabasePassword,
                })
                .Build())
            .BuildServiceProvider();
        var links = database.GetRequiredService<ITelegramLinkGateway>();
        await CreateTableAsync(database, links);
        try
        {
            await ExecuteAsync($"INSERT INTO telegram_chat (chat_id, patron_id, registered_at) VALUES ({known}, {patronId}, UTC_TIMESTAMP()), ({unknown}, {AbsentPatronNumber}, UTC_TIMESTAMP())");

            var all = await SearchAsync(host, links, null);
            var ofPatron = Assert.Single(all.Links, link => link.ChatId == Text(known));
            Assert.Equal(
                new TelegramLinkPatronResponse(
                    Text(patronId),
                    cardNumber,
                    $"{patron.GetProperty("firstname").GetString()} {patron.GetProperty("surname").GetString()}"),
                ofPatron.Patron);
            Assert.Null(Assert.Single(all.Links, link => link.ChatId == Text(unknown)).Patron);

            var found = await SearchAsync(host, links, $"0{cardNumber}");
            Assert.Equal([ofPatron], found.Links);
            Assert.Equal(1, found.Total);
        }
        finally
        {
            await ExecuteAsync($"DELETE FROM telegram_chat WHERE chat_id IN ({known}, {unknown})");
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Text(long number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>Lets the backend's own start create the table, and waits until the links can be read.</summary>
    private static async Task CreateTableAsync(ServiceProvider database, ITelegramLinkGateway links)
    {
        await Assert.Single(database.GetServices<IHostedService>()).StartAsync(Cancellation);
        Assert.True(ListPage.TryCreate(1, 1, out var page));
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (await links.ListAsync(null, page, Cancellation) is null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The throwaway MariaDB does not answer. Run scripts/test-telegram-db.sh start.");
            await Task.Delay(200, Cancellation);
        }
    }

    private static async Task<TelegramLinkPageResponse> SearchAsync(TestKohaHost host, ITelegramLinkGateway links, string? text)
    {
        var result = await host.Create<SearchTelegramLinksUseCase>(links)
            .ExecuteAsync(new SearchTelegramLinksRequest(text, 1, 100), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a page of links, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task ExecuteAsync(string sql)
    {
        var (host, port) = (DatabaseAddress.Split(':')[0], DatabaseAddress.Split(':')[1]);
        await using var connection = new MySqlConnection(
            $"Server={host};Port={port};Database=minioasis_telegram;User ID=minioasis_telegram;Password={DatabasePassword};Pooling=False");
        await connection.OpenAsync(CancellationToken.None);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
