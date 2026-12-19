using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads a title's record before an edit, saves the edit, and sets the material type of its copies (brief 014, rules 3
/// and 4). Each write is sent one time and never again (rule 8). A failure of Koha is thrown as
/// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IUpdateTitleGateway
{
    /// <summary>
    /// Returns the title's fields and its whole record, or <c>null</c> when the title is not found.
    /// </summary>
    Task<TitleRecord?> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="current"/> back with the places of brief 013, rule 7, changed to the values of
    /// <paramref name="title"/>, and every other field unchanged (brief 014, rule 3).
    /// </summary>
    Task UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken);

    /// <summary>Returns the material type of every copy of the title.</summary>
    Task<IReadOnlyList<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>Sets the material type of one copy, and changes nothing else of it.</summary>
    Task SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken);
}
