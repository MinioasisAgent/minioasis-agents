namespace Minioasis.Application.Fines.Requests;

/// <summary>The input to waive one charge: the patron number and the charge number as the client sent them.</summary>
public sealed record WaiveChargeRequest(string? PatronId, string? ChargeId);
