namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to pay what a patron owes: the patron number as the client sent it, and the amount of the body, or
/// <c>null</c> when the body is not a JSON object with a number <c>amount</c> that fits in a decimal.
/// </summary>
public sealed record PayFinesRequest(string? PatronId, decimal? Amount);
