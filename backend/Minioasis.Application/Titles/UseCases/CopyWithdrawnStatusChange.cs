using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// The steps that withdrawing a copy and putting it back share (brief 055): checks both numbers, reads the copy's status,
/// writes nothing when the copy already has the requested status, refuses to withdraw a copy that is on loan or reserved
/// for a patron (rule 1), and otherwise sends the change one time and never again (rule 3).
/// </summary>
public sealed class CopyWithdrawnStatusChange(ICopyStatusGateway copies)
{
    private const string CheckedOutStatus = "checked_out";
    private const string OnHoldStatus = "on_hold";
    private const string WithdrawnStatus = "withdrawn";

    /// <summary>
    /// Withdraws the copy when <paramref name="withdrawn"/> is true, and puts it back when it is false. A copy is put back
    /// whatever its other statuses are, also when it is on loan (rule 2).
    /// </summary>
    internal async Task<ApplicationResult<CopyChangedResponse>> ChangeAsync(
        string? id,
        string? copyIdText,
        bool withdrawn,
        CancellationToken cancellationToken)
    {
        if (!TitleId.TryCreate(id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        if (!ItemId.TryCreate(copyIdText, out var copyId))
        {
            return Failure(TitleErrorDefinitions.InvalidCopyIdentifier, TitleRules.NoMetadata);
        }

        var status = await copies.ReadCopyStatusAsync(titleId, copyId, cancellationToken);
        if (status is null)
        {
            return Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
        }

        if (status.Contains(WithdrawnStatus, StringComparer.Ordinal) == withdrawn)
        {
            return Changed(copyId);
        }

        if (withdrawn && status.Contains(CheckedOutStatus, StringComparer.Ordinal))
        {
            return Failure(TitleErrorDefinitions.CopyOnLoan, TitleRules.NoMetadata);
        }

        if (withdrawn && status.Contains(OnHoldStatus, StringComparer.Ordinal))
        {
            return Failure(TitleErrorDefinitions.CopySetAside, TitleRules.NoMetadata);
        }

        return await copies.SetCopyWithdrawnAsync(titleId, copyId, withdrawn, cancellationToken)
            ? Changed(copyId)
            : Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
    }

    private static ApplicationResult<CopyChangedResponse> Changed(ItemId copyId) =>
        ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString()));

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, metadata));
}
