namespace Minioasis.Application.Fines.Responses;

/// <summary>One page of a patron's payments, waivers, and other credits, and the number of all of them (brief 022, step 9).</summary>
public sealed record CreditPageResponse(int Total, IReadOnlyList<CreditResponse> Credits);
