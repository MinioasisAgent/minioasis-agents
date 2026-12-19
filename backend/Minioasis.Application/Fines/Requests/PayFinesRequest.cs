namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to pay what a patron owes: the patron number as the client sent it, and the amount of the body, or
/// <c>null</c> when it is missing or null.
/// </summary>
public sealed record PayFinesRequest(string? PatronId, decimal? Amount);
