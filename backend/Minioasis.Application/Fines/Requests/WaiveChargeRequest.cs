namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to waive one charge: the patron number and the charge number as the client sent them, and the reason of
/// the body, or <c>null</c> when it is missing or null.
/// </summary>
public sealed record WaiveChargeRequest(string? PatronId, string? ChargeId, string? Reason);
