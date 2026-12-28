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
using System.Text.Json;
using Xunit;

namespace Minioasis.Telegram.Tests;

public sealed class TelegramServiceCollectionExtensionsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("minioasis-telegram-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void Without_a_token_no_bot_is_registered()
    {
        var services = new ServiceCollection();

        services.AddTelegramBot(new ConfigurationBuilder().Build());

        Assert.Empty(services);
    }

    [Fact]
    public void A_token_without_a_database_path_stops_the_startup()
    {
        var settings = new Dictionary<string, string?> { [TelegramServiceCollectionExtensions.TokenSetting] = "123:secret" };

        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddTelegramBot(new ConfigurationBuilder().AddInMemoryCollection(settings).Build()));

        Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Decision_12_with_a_token_the_bot_replaces_the_silent_notice_port_with_its_own_queue()
    {
        var settings = new Dictionary<string, string?>
        {
            [TelegramServiceCollectionExtensions.TokenSetting] = "123:test",
            [TelegramServiceCollectionExtensions.DatabasePathSetting] = Path.Combine(folder, "telegram.db"),
        };
        var services = new ServiceCollection();
        services.AddApplication();

        services.AddTelegramBot(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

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
            [TelegramServiceCollectionExtensions.DatabasePathSetting] = Path.Combine(folder, "telegram.db"),
        });
        builder.Services.AddApplication();
        builder.Services.AddSingleton(LostBookCharge.TryCreate("2", out var lostCharge) ? lostCharge : throw new InvalidOperationException());
        builder.Services.AddSingleton(provider => new LibraryCalendar(
            provider.GetRequiredService<TimeProvider>(),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur")));
        builder.Services.AddTelegramBot(builder.Configuration);
        using var host = builder.Build();
        await host.StartAsync(cancellationToken);

        var (sentPath, message) = await sent.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        await host.StopAsync(cancellationToken);

        Assert.Equal("/bot123:test/sendMessage", sentPath);
        Assert.Equal(42, message.GetProperty("chat_id").GetInt64());
        Assert.Equal(MinioasisBot.Help, message.GetProperty("text").GetString());
        Assert.Equal("Html", message.GetProperty("parse_mode").GetString());
    }
}
