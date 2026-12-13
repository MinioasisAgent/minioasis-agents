using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Adds a copy to a title (brief 013, <c>addCopy</c>): checks the title's number, then the fields, then the source
/// against the source list (brief 026, rule 5), then creates the copy. The copy is sent one time and never again
/// (rule 9).
/// </summary>
internal sealed class AddCopyUseCase(
    IFindCatalogueEntryGateway catalogueEntries,
    IAddCopyGateway copies) : IAddCopyUseCase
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

        if (copy.Source is not null)
        {
            var source = await TitleRules.ListedNameAsync(
                catalogueEntries,
                CatalogueList.Sources,
                copy.Source,
                TitleErrorDefinitions.InvalidSource,
                cancellationToken);
            if (!source.IsListed)
            {
                return Failure(source.Error, TitleRules.NoMetadata);
            }

            copy = copy.WithSource(source.Name);
        }

        var created = await copies.AddCopyAsync(titleId, copy, cancellationToken);
        if (created.IsAdded)
        {
            return ApplicationResult<CopyCreatedResponse>.Success(new CopyCreatedResponse(
                created.Copy.Id.ToString(CultureInfo.InvariantCulture),
                created.Copy.Barcode,
                created.Copy.ShelfMark,
                created.Copy.Source,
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
