namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to correct one deposit entry (brief 061, part 3): the patron number and the charge number as the client
/// sent them, and the reason of the body, or <c>null</c> when it is missing or null.
/// </summary>
public sealed record CorrectChargeRequest(string? PatronId, string? ChargeId, string? Reason);
