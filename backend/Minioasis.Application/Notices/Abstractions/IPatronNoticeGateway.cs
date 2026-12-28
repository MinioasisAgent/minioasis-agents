using Minioasis.Application.Notices.Models;

namespace Minioasis.Application.Notices.Abstractions;

/// <summary>
/// The notification port of brief 038, part 3, "Where the rules live": after a staff action of step 13 has finished
/// every write, its use case hands over what happened, to which patron, and for which title. The use case knows nothing
/// about how the patron is told; the patrons' Telegram bot implements the port, and without the bot it does nothing.
/// </summary>
public interface IPatronNoticeGateway
{
    /// <summary>
    /// Hands over the notices of one staff action, in the order in which they are to be sent. It returns at once and
    /// never throws, because the staff action has already succeeded and must not wait for the notices (decision 12).
    /// </summary>
    void Send(IReadOnlyList<PatronNotice> notices);
}
