using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;

namespace Minioasis.Application.Notices.Adapters;

/// <summary>
/// The default of the notification port, which sends nothing. It stays in place when the patrons' Telegram bot is not
/// started, or is removed (brief 038, part 3, "Where the rules live").
/// </summary>
public sealed class SilentPatronNoticeAdapter : IPatronNoticeGateway
{
    public void Send(IReadOnlyList<PatronNotice> notices)
    {
    }
}
