using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Adds a title (brief 013, <c>addTitle</c>): checks every field, the languages included (brief 050, rule 2), then the
/// material type against the library system's list, then the publisher, the series, and the tags against their own
/// lists with one read (brief 032, rule 3), then creates the title. The title is sent one time and never again (rule 9).
/// </summary>
public sealed class AddTitleUseCase(
    IListMaterialTypesGateway materialTypes,
    IReadCatalogueEntriesGateway catalogueEntries,
    IAddTitleGateway titles) : IUseCase<AddTitleRequest, TitleCreatedResponse>
{
    public async Task<ApplicationResult<TitleCreatedResponse>> ExecuteAsync(
        AddTitleRequest request,
        CancellationToken cancellationToken)
    {
        if (!NewTitle.TryCreate(request, out var title, out var invalid))
        {
            return Failure(invalid);
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        if (!Contains(materialTypeList, title.MaterialTypeId))
        {
            return Failure(TitleErrorDefinitions.InvalidMaterialType);
        }

        if (await TitleRules.CheckListEntriesAsync(catalogueEntries, title, current: null, cancellationToken) is { } refused)
        {
            return Failure(refused);
        }

        var created = await titles.AddTitleAsync(title, cancellationToken);
        return ApplicationResult<TitleCreatedResponse>.Success(new TitleCreatedResponse(created.ToString()));
    }

    /// <summary>The comparison is exact (rule 5).</summary>
    private static bool Contains(IEnumerable<CatalogueValue> values, string code) =>
        values.Any(value => string.Equals(value.Code, code, StringComparison.Ordinal));

    private static ApplicationResult<TitleCreatedResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleCreatedResponse>.Failure(
            new ApplicationError(definition, TitleRules.NoMetadata));
}
