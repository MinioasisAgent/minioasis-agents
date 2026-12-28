using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;

namespace Minioasis.Application.Tests.Shared.TestDoubles;

/// <summary>The notification port of brief 038 as a recording double: it keeps the notices of each staff action in order.</summary>
internal sealed class RecordingPatronNoticeGateway : IPatronNoticeGateway
{
    public List<IReadOnlyList<PatronNotice>> Actions { get; } = [];

    /// <summary>Every notice of every action, in order.</summary>
    public IReadOnlyList<PatronNotice> Notices => [.. Actions.SelectMany(action => action)];

    public void Send(IReadOnlyList<PatronNotice> notices) => Actions.Add(notices);
}
