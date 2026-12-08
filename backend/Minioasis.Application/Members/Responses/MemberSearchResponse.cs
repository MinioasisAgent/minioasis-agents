namespace Minioasis.Application.Members.Responses;

/// <summary>
/// The result of a search: the number of all members that match, and at most the first 50 of them (brief 006, part 3).
/// </summary>
public sealed record MemberSearchResponse(int Total, IReadOnlyList<MemberSummaryResponse> Members);
