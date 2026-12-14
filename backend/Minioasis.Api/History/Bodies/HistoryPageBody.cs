using Minioasis.Application.History.Responses;

namespace Minioasis.Api.History.Bodies;

/// <summary>
/// The JSON body of <c>searchHistory</c>'s 200, the schema <c>HistoryPage</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record HistoryPageBody(int Total, IReadOnlyList<HistoryEventBody> Events)
{
    public static HistoryPageBody From(HistoryPageResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new HistoryPageBody(response.Total, [.. response.Events.Select(HistoryEventBody.From)]);
    }
}
