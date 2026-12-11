namespace Minioasis.Application.Fines.Requests;

/// <summary>The input to show what a patron owes: the patron number as the client sent it.</summary>
public sealed record GetPatronFinesRequest(string? PatronId);
