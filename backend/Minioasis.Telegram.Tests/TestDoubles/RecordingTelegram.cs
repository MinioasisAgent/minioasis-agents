using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Minioasis.Telegram.Tests.TestDoubles;

/// <summary>
/// Telegram's server as a handler double: it records each call's method and JSON body, and answers as Telegram does, with
/// a new message id, from 1, for each message sent. It holds each getUpdates call open for 30 seconds, as a long poll
/// without new messages. It refuses every message to a chat in <see cref="Refused"/>, as Telegram does when the patron
/// has blocked the bot.
/// </summary>
internal sealed class RecordingTelegram : HttpMessageHandler
{
    private readonly ConcurrentQueue<(string Method, JsonElement Body)> calls = new();
    private int messageId;

    public HashSet<long> Refused { get; } = [];

    public IReadOnlyList<(string Method, JsonElement Body)> Calls => [.. calls];

    /// <summary>The texts that sendMessage sent to <paramref name="chatId"/>, in order.</summary>
    public IReadOnlyList<string> TextsTo(long chatId) =>
    [
        .. Calls.Where(call => call.Method == "sendMessage" && call.Body.GetProperty("chat_id").GetInt64() == chatId)
            .Select(call => call.Body.GetProperty("text").GetString()!),
    ];

    /// <summary>The chats that received at least one message.</summary>
    public IReadOnlySet<long> Recipients =>
        Calls.Where(call => call.Method == "sendMessage").Select(call => call.Body.GetProperty("chat_id").GetInt64()).ToHashSet();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var method = request.RequestUri!.Segments[^1];
        var body = request.Content is null
            ? default
            : JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken)).RootElement.Clone();
        calls.Enqueue((method, body));
        if (method == "sendMessage" && Refused.Contains(body.GetProperty("chat_id").GetInt64()))
        {
            return new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent(
                    """{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}""",
                    Encoding.UTF8,
                    "application/json"),
            };
        }

        if (method == "getUpdates")
        {
            // Telegram holds a long poll open while no message arrives; the bot's test runs end it by stopping the bot.
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
        }

        var result = method switch
        {
            "answerCallbackQuery" => "true",
            "getUpdates" => "[]",
            _ => $$$"""{"message_id":{{{Interlocked.Increment(ref messageId)}}},"date":0,"chat":{"id":{{{body.GetProperty("chat_id").GetInt64()}}},"type":"private"}}""",
        };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"ok":true,"result":{{result}}}""", Encoding.UTF8, "application/json"),
        };
    }
}
