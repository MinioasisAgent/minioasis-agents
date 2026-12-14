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

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Adds a title (brief 013, <c>addTitle</c>): checks every field, then the material type and the languages against the
/// library system's lists, then the publisher, the series, and the tags against their own lists with one read (brief
/// 032, rule 3), then creates the title. The title is sent one time and never again (rule 9).
/// </summary>
public sealed class AddTitleUseCase(
    IListMaterialTypesGateway materialTypes,
    IListLanguagesGateway languages,
    IReadCatalogueEntriesGateway catalogueEntries,
    IAddTitleGateway titles) : IUseCase<AddTitleRequest, TitleCreatedResponse>
{
    public async Task<ApplicationResult<TitleCreatedResponse>> ExecuteAsync(
        AddTitleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NewTitle.TryCreate(request, out var title, out var invalid))
        {
            return Failure(invalid);
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        if (!materialTypeList.IsListed)
        {
            return Failure(ListRules.ErrorOf(materialTypeList.Outcome));
        }

        if (!Contains(materialTypeList.Entries, title.MaterialTypeId))
        {
            return Failure(TitleErrorDefinitions.InvalidMaterialType);
        }

        var languageList = await languages.ListLanguagesAsync(cancellationToken);
        if (!languageList.IsListed)
        {
            return Failure(ListRules.ErrorOf(languageList.Outcome));
        }

        if (title.LanguageIds.Any(languageId => !Contains(languageList.Entries, languageId)))
        {
            return Failure(TitleErrorDefinitions.InvalidLanguage);
        }

        if (await TitleRules.CheckListEntriesAsync(catalogueEntries, title, current: null, cancellationToken) is { } refused)
        {
            return Failure(refused);
        }

        var created = await titles.AddTitleAsync(title, cancellationToken);
        if (!created.IsAdded)
        {
            return Failure(ErrorOf(created.Outcome));
        }

        return ApplicationResult<TitleCreatedResponse>.Success(new TitleCreatedResponse(created.TitleId.ToString()));
    }

    /// <summary>The comparison is exact (rule 5).</summary>
    private static bool Contains(IEnumerable<CatalogueValue> values, string code) =>
        values.Any(value => string.Equals(value.Code, code, StringComparison.Ordinal));

    private static ApplicationErrorDefinition ErrorOf(AddTitleOutcome outcome) => outcome switch
    {
        AddTitleOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        AddTitleOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        AddTitleOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };

    private static ApplicationResult<TitleCreatedResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleCreatedResponse>.Failure(
            new ApplicationError(definition, TitleOperationNames.Add, TitleRules.NoMetadata));
}
