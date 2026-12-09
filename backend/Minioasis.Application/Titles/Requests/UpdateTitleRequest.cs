namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to edit a title (brief 014, part 3): the title's number from the route, and the fields of the body, which
/// are those of add title. Neither is validated yet.
/// </summary>
/// <param name="Id">The title's number, exactly as it appeared in the route.</param>
public sealed record UpdateTitleRequest(string? Id, AddTitleRequest Fields);
