namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to defer a charge or to undo its deferral: the patron number and the charge number as the client sent
/// them (brief 030, part 3).
/// </summary>
public sealed record ChargeDeferralRequest(string? PatronId, string? ChargeId);
