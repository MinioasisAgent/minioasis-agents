using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using System.Threading.Channels;

namespace Minioasis.Telegram;

/// <summary>
/// The bot's implementation of the notification port (brief 038, part 3): it keeps the notices of each staff action in
/// memory until the bot sends them, so that the staff action never waits for Telegram (decision 12). A notice that is
/// waiting when the backend stops is lost. When the bot does not run, for example because its SQLite file cannot be
/// opened, the oldest notices are dropped once <see cref="Capacity"/> actions wait, so that memory stays bounded.
/// </summary>
internal sealed class TelegramNoticeQueue : IPatronNoticeGateway
{
    /// <summary>The most staff actions whose notices wait to be sent.</summary>
    private const int Capacity = 1000;

    private readonly Channel<IReadOnlyList<PatronNotice>> channel = Channel.CreateBounded<IReadOnlyList<PatronNotice>>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    /// <summary>The notices of each staff action, in the order of the actions.</summary>
    public ChannelReader<IReadOnlyList<PatronNotice>> Reader => channel.Reader;

    public void Send(IReadOnlyList<PatronNotice> notices)
    {
        if (notices.Count > 0)
        {
            channel.Writer.TryWrite(notices);
        }
    }
}
