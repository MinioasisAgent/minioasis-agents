using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Minioasis.Application;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Outcomes;
using Minioasis.Telegram.Tests.TestDoubles;
using System.Text.Json;
using Xunit;

namespace Minioasis.Telegram.Tests;

[Collection(TelegramDatabaseCollection.Name)]
public sealed class TelegramServiceCollectionExtensionsTests : IAsyncLifetime
{
    private static readonly string DatabaseAddress = $"{TestTelegramDatabase.Host}:{TestTelegramDatabase.Port}";

    public async ValueTask InitializeAsync() => await TestTelegramDatabase.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(null, null)]
    [InlineData("127.0.0.1:5307", null)]
    [InlineData(null, "a-password")]
    public async Task Decision_062_4_without_a_token_the_database_may_be_missing_and_the_links_are_unavailable(string? address, string? password)
    {
        await using var provider = Provider(token: null, address, password);

        Assert.Empty(provider.GetServices<IHostedService>());
        Assert.Equal(
            RemoveTelegramLinkOutcome.Unavailable,
            (await provider.GetRequiredService<ITelegramLinkGateway>().RemoveAsync(1, TestContext.Current.CancellationToken)).Outcome);
    }

    [Fact]
    public async Task Decision_062_3_without_a_token_the_table_is_created_and_no_bot_runs()
    {
        await TestTelegramDatabase.ExecuteAsync("DROP TABLE telegram_chat");
        await using var provider = Provider(token: null, DatabaseAddress, TestTelegramDatabase.Password);

        var setup = Assert.IsType<TelegramDatabaseSetup>(Assert.Single(provider.GetServices<IHostedService>()));
        await setup.StartAsync(TestContext.Current.CancellationToken);
        await setup.Completed.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(
            RemoveTelegramLinkOutcome.NotFound,
            (await provider.GetRequiredService<ITelegramLinkGateway>().RemoveAsync(1, TestContext.Current.CancellationToken)).Outcome);
    }

    [Theory]
    [InlineData(null, "a-password")]
    [InlineData("127.0.0.1:5307", " ")]
    public void Decision_062_4_a_token_without_the_database_stops_the_startup(string? address, string? password)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Provider("123:secret", address, password));

        Assert.Contains(TelegramServiceCollectionExtensions.DatabaseAddressSetting, exception.Message, StringComparison.Ordinal);
        Assert.Contains(TelegramServiceCollectionExtensions.DatabasePasswordSetting, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("a-password", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData(":5306")]
    [InlineData("127.0.0.1:0")]
    [InlineData("127.0.0.1:mariadb")]
    public void A_database_address_that_is_not_a_host_and_a_port_stops_the_startup_and_the_message_names_the_setting(string address)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Provider(token: null, address, "a-password"));

        Assert.Contains(TelegramServiceCollectionExtensions.DatabaseAddressSetting, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("a-password", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Decision_12_with_a_token_the_bot_replaces_the_silent_notice_port_with_its_own_queue()
    {
        var services = new ServiceCollection();
        services.AddApplication();

        services.AddTelegram(Configuration("123:test", DatabaseAddress, TestTelegramDatabase.Password));

        var port = Assert.Single(services, service => service.ServiceType == typeof(IPatronNoticeGateway));
        Assert.Equal(ServiceLifetime.Singleton, port.Lifetime);
        Assert.IsType<TelegramNoticeQueue>(port.ImplementationInstance);
    }

    /// <summary>
    /// One run of the real bot against a local Telegram server at the configured address, as tundx's proxy will be:
    /// the server gives a /start message to getUpdates and records the bot's sendMessage.
    /// </summary>
    [Fact]
    public async Task The_bot_answers_start_through_the_configured_Telegram_address()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sent = new TaskCompletionSource<(string Path, JsonElement Body)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivered = 0;
        var server = WebApplication.CreateSlimBuilder();
        server.WebHost.UseUrls("http://127.0.0.1:0");
        await using var telegram = server.Build();
        telegram.Run(async context =>
        {
            var path = context.Request.Path.Value!;
            using var body = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            string result;
            if (path.EndsWith("/getUpdates", StringComparison.Ordinal))
            {
                if (Interlocked.Exchange(ref delivered, 1) == 0)
                {
                    result = """[{"update_id":7,"message":{"message_id":1,"date":0,"chat":{"id":42,"type":"private"},"text":"/start"}}]""";
                }
                else
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), context.RequestAborted);
                    result = "[]";
                }
            }
            else
            {
                sent.TrySetResult((path, body.RootElement.Clone()));
                result = """{"message_id":2,"date":0,"chat":{"id":42,"type":"private"}}""";
            }

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync($$"""{"ok":true,"result":{{result}}}""", context.RequestAborted);
        });
        await telegram.StartAsync(cancellationToken);
        var address = telegram.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [TelegramServiceCollectionExtensions.TokenSetting] = "123:test",
            [TelegramServiceCollectionExtensions.ApiUrlSetting] = address,
            [TelegramServiceCollectionExtensions.DatabaseAddressSetting] = DatabaseAddress,
            [TelegramServiceCollectionExtensions.DatabasePasswordSetting] = TestTelegramDatabase.Password,
        });
        builder.Services.AddApplication();
        builder.Services.AddSingleton(LostBookCharge.TryCreate("2", out var lostCharge) ? lostCharge : throw new InvalidOperationException());
        builder.Services.AddSingleton(provider => new LibraryCalendar(
            provider.GetRequiredService<TimeProvider>(),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur")));
        builder.Services.AddTelegram(builder.Configuration);
        using var host = builder.Build();
        await host.StartAsync(cancellationToken);

        var (sentPath, message) = await sent.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        await host.StopAsync(cancellationToken);

        Assert.Equal("/bot123:test/sendMessage", sentPath);
        Assert.Equal(42, message.GetProperty("chat_id").GetInt64());
        Assert.Equal(MinioasisBot.Help, message.GetProperty("text").GetString());
        Assert.Equal("Html", message.GetProperty("parse_mode").GetString());
    }

    private static ServiceProvider Provider(string? token, string? address, string? password) =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddTelegram(Configuration(token, address, password))
            .BuildServiceProvider();

    private static IConfiguration Configuration(string? token, string? address, string? password) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [TelegramServiceCollectionExtensions.TokenSetting] = token,
                [TelegramServiceCollectionExtensions.DatabaseAddressSetting] = address,
                [TelegramServiceCollectionExtensions.DatabasePasswordSetting] = password,
            })
            .Build();
}
