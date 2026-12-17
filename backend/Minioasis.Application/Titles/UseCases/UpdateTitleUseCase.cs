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
/// Edits a title (brief 014, <c>updateTitle</c>): checks the number and every field as add title does, reads the two
/// lists and the record, checks the publisher, the series, and the tags against their own lists unless the record
/// holds them now (brief 032, rule 3), saves the record with only Minioasis's own fields changed, and then gives every
/// copy whose
/// material type differs the title's material type, one copy after another. Each write is sent one time and never
/// again (rule 8). Saving the same values again completes the copies that a failure left out (rule 4).
/// </summary>
public sealed class UpdateTitleUseCase(
    IListMaterialTypesGateway materialTypes,
    IListLanguagesGateway languages,
    IReadCatalogueEntriesGateway catalogueEntries,
    IUpdateTitleGateway titles) : IUseCase<UpdateTitleRequest, TitleChangedResponse>
{
    public async Task<ApplicationResult<TitleChangedResponse>> ExecuteAsync(
        UpdateTitleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier);
        }

        // Rule 2: a binding that is not in the list is still accepted when the record holds it now. Only the record can
        // show that, so this one refusal waits for the record. The binding is the last field checked, so every other
        // field has passed when it is the refusal.
        if (!NewTitle.TryCreate(request.Fields, out var title, out var invalid)
            && invalid != TitleErrorDefinitions.InvalidBinding)
        {
            return Failure(invalid);
        }

        var materialTypeList = await materialTypes.ListMaterialTypesAsync(cancellationToken);
        var languageList = await languages.ListLanguagesAsync(cancellationToken);
        var record = await titles.ReadTitleRecordAsync(titleId, cancellationToken);
        if (record is null)
        {
            return Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId));
        }

        var current = record.Fields;
        if (title is null && !NewTitle.TryCreate(request.Fields, current.Binding, out title, out invalid))
        {
            return Failure(invalid);
        }

        if (!IsListedOrKept(materialTypeList, title.MaterialTypeId, [current.MaterialTypeId]))
        {
            return Failure(TitleErrorDefinitions.InvalidMaterialType);
        }

        // Brief 032, rule 2: each language is in the list, or is one that the record holds now.
        if (title.LanguageIds.Any(languageId => !IsListedOrKept(languageList, languageId, current.LanguageIds)))
        {
            return Failure(TitleErrorDefinitions.InvalidLanguage);
        }

        // Brief 032, rule 3: a value that the record holds now in the same place is kept, so the lists are read only
        // for the other values.
        if (await TitleRules.CheckListEntriesAsync(catalogueEntries, title, current, cancellationToken) is { } refused)
        {
            return Failure(refused);
        }

        await titles.UpdateTitleAsync(titleId, record, title, cancellationToken);
        var copies = await titles.ListCopyMaterialTypesAsync(titleId, cancellationToken);

        // Rule 4: a failure stops the copies that remain and fails the request. Saving again sets them, because every
        // copy that differs is set, not only after a change of material type.
        foreach (var copy in copies
            .Where(copy => !string.Equals(copy.MaterialTypeId, title.MaterialTypeId, StringComparison.Ordinal))
            .OrderBy(copy => copy.CopyId))
        {
            await titles.SetCopyMaterialTypeAsync(titleId, copy.CopyId, title.MaterialTypeId, cancellationToken);
        }

        return ApplicationResult<TitleChangedResponse>.Success(new TitleChangedResponse(titleId.ToString()));
    }

    /// <summary>
    /// The code is in the list, or it is one of the values that the record holds now in its place (rule 2; brief 032,
    /// rule 2). Both comparisons are exact, as in add title (brief 013, rule 5), except that a held value is trimmed as
    /// the code is, so that a value from the data migration with outer white space can be saved; the trimmed value is
    /// written.
    /// </summary>
    private static bool IsListedOrKept(IEnumerable<CatalogueValue> values, string code, IEnumerable<string?> kept) =>
        kept.Any(held => TitleRules.IsHeld(code, held))
        || values.Any(value => string.Equals(value.Code, code, StringComparison.Ordinal));

    private static ApplicationResult<TitleChangedResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, TitleRules.NoMetadata);

    private static ApplicationResult<TitleChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleChangedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.Update, metadata));
}
