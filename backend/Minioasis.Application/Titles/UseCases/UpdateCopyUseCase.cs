using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Edits a copy of a title (brief 014, <c>updateCopy</c>): checks the title's number, the copy's number, and then the
/// fields as add copy does. A source that is given is kept when the copy holds it now, and must otherwise be the number
/// of an entry of the source list (brief 032, rule 3). Then only the copy's barcode, shelf mark, source, and price change; a
/// copy saved without a source or a price loses it (brief 031, rule 1). The change is sent one time and never again (rule 8).
/// </summary>
public sealed class UpdateCopyUseCase(
    IReadCatalogueEntriesGateway catalogueEntries,
    IUpdateCopyGateway copies) : IUseCase<UpdateCopyRequest, CopyChangedResponse>
{
    public async Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(
        UpdateCopyRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Fields.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        if (!ItemId.TryCreate(request.CopyId, out var copyId))
        {
            return Failure(TitleErrorDefinitions.InvalidCopyIdentifier, TitleRules.NoMetadata);
        }

        if (!NewCopy.TryCreate(request.Fields, out var copy, out var invalid))
        {
            return Failure(invalid, TitleRules.NoMetadata);
        }

        if (copy.SourceId is { } sourceId)
        {
            var held = await copies.ReadCopySourceAsync(titleId, copyId, cancellationToken);
            switch (held.Outcome)
            {
                case ReadCopyOutcome.Found:
                    break;
                case ReadCopyOutcome.CopyNotFound:
                    return Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
                case ReadCopyOutcome.AuthenticationFailed:
                    return Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata);
                case ReadCopyOutcome.InvalidResponse:
                    return Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata);
                case ReadCopyOutcome.Unavailable:
                    return Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata);
                default:
                    throw new InvalidOperationException($"The gateway returned the unknown outcome {held.Outcome}.");
            }

            if (!TitleRules.IsHeld(sourceId, held.Source))
            {
                var (entries, entriesError) = await TitleRules.ReadCatalogueEntriesAsync(
                    catalogueEntries,
                    [sourceId],
                    cancellationToken);
                if (entries is null)
                {
                    return Failure(entriesError!, TitleRules.NoMetadata);
                }

                if (!TitleRules.IsEntryOf(entries, CatalogueList.Sources, sourceId, out _))
                {
                    return Failure(TitleErrorDefinitions.InvalidSource, TitleRules.NoMetadata);
                }
            }
        }

        var updated = await copies.UpdateCopyAsync(titleId, copyId, copy, cancellationToken);
        return updated switch
        {
            UpdateCopyOutcome.Updated => ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString())),
            UpdateCopyOutcome.CopyNotFound => Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId)),
            UpdateCopyOutcome.BarcodeInUse => Failure(
                TitleErrorDefinitions.BarcodeInUse,
                new Dictionary<string, string> { ["barcode"] = copy.Barcode }),
            UpdateCopyOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata),
            UpdateCopyOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata),
            UpdateCopyOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {updated}."),
        };
    }

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.UpdateCopy, metadata));
}
