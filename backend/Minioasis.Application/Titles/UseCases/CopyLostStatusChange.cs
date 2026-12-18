using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// The steps that marking a copy as lost and marking it as found share (brief 031): checks both numbers, reads the
/// copy's status, refuses a copy on loan (rules 2 and 3), writes nothing when the copy already has the requested
/// status, and otherwise sends the change one time and never again (rule 4).
/// </summary>
public sealed class CopyLostStatusChange(ICopyLostGateway copies)
{
    private const string CheckedOutStatus = "checked_out";
    private const string LostStatus = "lost";

    /// <summary>
    /// Gives the copy the lost status when <paramref name="lost"/> is true, and takes it away when it is false.
    /// </summary>
    internal async Task<ApplicationResult<CopyChangedResponse>> ChangeAsync(
        string? id,
        string? copyIdText,
        bool lost,
        string operation,
        CancellationToken cancellationToken)
    {
        if (!TitleId.TryCreate(id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata, operation);
        }

        if (!ItemId.TryCreate(copyIdText, out var copyId))
        {
            return Failure(TitleErrorDefinitions.InvalidCopyIdentifier, TitleRules.NoMetadata, operation);
        }

        var status = await copies.ReadCopyStatusAsync(titleId, copyId, cancellationToken);
        if (status is null)
        {
            return Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId), operation);
        }

        if (status.Contains(CheckedOutStatus, StringComparer.Ordinal))
        {
            return Failure(TitleErrorDefinitions.CopyOnLoan, TitleRules.NoMetadata, operation);
        }

        if (status.Contains(LostStatus, StringComparer.Ordinal) == lost)
        {
            return Changed(copyId);
        }

        return await copies.SetCopyLostAsync(titleId, copyId, lost, cancellationToken)
            ? Changed(copyId)
            : Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId), operation);
    }

    private static ApplicationResult<CopyChangedResponse> Changed(ItemId copyId) =>
        ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString()));

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata,
        string operation) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, operation, metadata));
}
