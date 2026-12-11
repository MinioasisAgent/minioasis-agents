namespace Minioasis.Application.Fines.Responses;

/// <summary>One page of a patron's charges and the number of all of them (brief 022, step 8).</summary>
public sealed record ChargePageResponse(int Total, IReadOnlyList<ChargeResponse> Charges);
