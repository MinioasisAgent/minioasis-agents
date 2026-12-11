namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to list a patron's payments and waivers: the patron number and the query parameters <c>page</c> and
/// <c>pageSize</c> as the client sent them.
/// </summary>
public sealed record ListPatronCreditsRequest(string? PatronId, string? Page, string? PageSize);
