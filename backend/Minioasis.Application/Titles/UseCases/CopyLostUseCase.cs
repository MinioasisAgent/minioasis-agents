using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Marks a copy as lost (brief 031, <c>markCopyLost</c>) or as found (<c>markCopyFound</c>): checks both numbers, reads
/// the copy's status, refuses a copy on loan (rules 2 and 3), writes nothing when the copy already has the requested
/// status, and otherwise sends the change one time and never again (rule 4).
/// </summary>
internal sealed class CopyLostUseCase(ICopyLostGateway copies) : IMarkCopyLostUseCase, IMarkCopyFoundUseCase
{
    private const string CheckedOutStatus = "checked_out";
    private const string LostStatus = "lost";

    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyLostRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ChangeAsync(request.Id, request.CopyId, lost: true, TitleOperationNames.MarkCopyLost, cancellationToken);
    }

    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyFoundRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ChangeAsync(request.Id, request.CopyId, lost: false, TitleOperationNames.MarkCopyFound, cancellationToken);
    }

    private async Task<ApplicationResult<CopyChangedResponse>> ChangeAsync(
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

        var held = await copies.ReadCopyStatusAsync(titleId, copyId, cancellationToken);
        if (!held.IsFound)
        {
            return held.Outcome switch
            {
                ReadCopyOutcome.CopyNotFound => Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId), operation),
                ReadCopyOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata, operation),
                ReadCopyOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata, operation),
                ReadCopyOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata, operation),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {held.Outcome}."),
            };
        }

        if (held.Status.Contains(CheckedOutStatus, StringComparer.Ordinal))
        {
            return Failure(TitleErrorDefinitions.CopyOnLoan, TitleRules.NoMetadata, operation);
        }

        if (held.Status.Contains(LostStatus, StringComparer.Ordinal) == lost)
        {
            return Changed(copyId);
        }

        var changed = await copies.SetCopyLostAsync(titleId, copyId, lost, cancellationToken);
        return changed switch
        {
            SetCopyLostOutcome.Changed => Changed(copyId),
            SetCopyLostOutcome.CopyNotFound => Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId), operation),
            SetCopyLostOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata, operation),
            SetCopyLostOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata, operation),
            SetCopyLostOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata, operation),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {changed}."),
        };
    }

    private static ApplicationResult<CopyChangedResponse> Changed(ItemId copyId) =>
        ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString()));

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata,
        string operation) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, operation, metadata));
}
