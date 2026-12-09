using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads a title's record before an edit, saves the edit, and sets the material type of its copies (brief 014, rules
/// 3 and 4). Each write is sent one time and never again (rule 8). Cancellation by the caller is thrown as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IUpdateTitleGateway
{
    /// <summary>Returns the title's fields and its whole record, or the outcome that prevented it.</summary>
    Task<TitleRecordGatewayResult> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="current"/> back with the places of brief 013, rule 7, changed to the values of
    /// <paramref name="title"/>, and every other field unchanged (brief 014, rule 3).
    /// </summary>
    Task<UpdateTitleOutcome> UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken);

    /// <summary>Returns the material type of every copy of the title, or the outcome that prevented it.</summary>
    Task<ListGatewayResult<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>Sets the material type of one copy, and changes nothing else of it.</summary>
    Task<UpdateTitleOutcome> SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken);
}
