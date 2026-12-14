using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Adds a copy to a title (brief 013, <c>addCopy</c>): checks the title's number, then the fields, then that the source
/// is the number of an entry of the source list (brief 032, rule 3), then creates the copy. The copy is sent one time and never again
/// (rule 9).
/// </summary>
public sealed class AddCopyUseCase(
    IReadCatalogueEntriesGateway catalogueEntries,
    IAddCopyGateway copies) : IUseCase<AddCopyRequest, CopyCreatedResponse>
{
    public async Task<ApplicationResult<CopyCreatedResponse>> ExecuteAsync(AddCopyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        if (!NewCopy.TryCreate(request, out var copy, out var invalid))
        {
            return Failure(invalid, TitleRules.NoMetadata);
        }

        var (entries, entriesError) = await TitleRules.ReadCatalogueEntriesAsync(
            catalogueEntries,
            [copy.SourceId],
            cancellationToken);
        if (entries is null)
        {
            return Failure(entriesError!, TitleRules.NoMetadata);
        }

        if (copy.SourceId is { } sourceId && !TitleRules.IsEntryOf(entries, CatalogueList.Sources, sourceId, out _))
        {
            return Failure(TitleErrorDefinitions.InvalidSource, TitleRules.NoMetadata);
        }

        var created = await copies.AddCopyAsync(titleId, copy, cancellationToken);
        if (created.IsAdded)
        {
            return ApplicationResult<CopyCreatedResponse>.Success(new CopyCreatedResponse(
                created.Copy.Id.ToString(CultureInfo.InvariantCulture),
                created.Copy.Barcode,
                created.Copy.ShelfMark,
                created.Copy.Source is { } source ? TitleRules.ListValueOf(entries, CatalogueList.Sources, source) : null,
                created.Copy.Price));
        }

        return created.Outcome switch
        {
            AddCopyOutcome.TitleNotFound => Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId)),
            AddCopyOutcome.BarcodeInUse => Failure(
                TitleErrorDefinitions.BarcodeInUse,
                new Dictionary<string, string> { ["barcode"] = copy.Barcode }),
            AddCopyOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata),
            AddCopyOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata),
            AddCopyOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {created.Outcome}."),
        };
    }

    private static ApplicationResult<CopyCreatedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<CopyCreatedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.AddCopy, metadata));
}
