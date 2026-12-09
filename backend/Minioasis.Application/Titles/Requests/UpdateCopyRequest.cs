namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to edit a copy (brief 014, part 3): the copy's number from the route, and the title's number from the
/// route with the fields of the body, as for add copy. None of them is validated yet.
/// </summary>
/// <param name="CopyId">The copy's number, exactly as it appeared in the route.</param>
public sealed record UpdateCopyRequest(string? CopyId, AddCopyRequest Fields);
